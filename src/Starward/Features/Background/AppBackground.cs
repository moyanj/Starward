using Microsoft.UI.Xaml.Controls;
using Microsoft.Extensions.Logging;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Starward.Core;
using Starward.Core.HoYoPlay;
using Windows.Foundation;
using System.ComponentModel;
using System.Collections.ObjectModel;
using System.IO;
using System.Threading.Tasks;
using Starward.Helpers;

namespace Starward.Features.Background;

/// <summary>Uno/Linux view surface for the original two-layer background composition.</summary>
public sealed partial class AppBackground : UserControl, INotifyPropertyChanged
{
    private static readonly ImageSource DefaultBackground = new BitmapImage(new Uri("ms-appx:///Assets/Image/UI_CutScene_1130320101A.png"));
    public static AppBackground Current { get; private set; } = null!;
    private readonly BackgroundService _backgroundService;
    private GameId? _currentGameId;
    private string? _themeImageUrl;
    private bool _isUpdateBackgroundRunning;
    private ObservableCollection<GameBackgroundModel>? _gameBackgrounds;
    private GameBackgroundModel? _currentGameBackground;

    public AppBackground()
    {
        InitializeComponent();
        Current = this;
        _backgroundService = AppConfig.GetService<BackgroundService>();
        BackgroundImageSource = DefaultBackground;
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public GameId? CurrentGameId
    {
        get => _currentGameId;
        set
        {
            if (Equals(_currentGameId, value)) return;
            _currentGameId = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(CurrentGameId)));
            _ = LoadGameBackgroundsAsync(value);
        }
    }

    public ObservableCollection<GameBackgroundModel>? GameBackgrounds
    {
        get => _gameBackgrounds;
        private set
        {
            if (ReferenceEquals(_gameBackgrounds, value)) return;
            _gameBackgrounds = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(GameBackgrounds)));
        }
    }

    public GameBackgroundModel? CurrentGameBackground
    {
        get => _currentGameBackground;
        private set
        {
            if (ReferenceEquals(_currentGameBackground, value)) return;
            _currentGameBackground = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(CurrentGameBackground)));
        }
    }

    public bool IsVideoPlaying { get; private set; }

    public ImageSource? BackgroundImageSource { get; private set; }

    public int VideoBgVolume
    {
        get => Math.Clamp(AppConfig.VideoBgVolume, 0, 100);
        set => AppConfig.VideoBgVolume = Math.Clamp(value, 0, 100);
    }

    public string? ThemeImageUrl
    {
        get => _themeImageUrl;
        private set
        {
            if (_themeImageUrl == value) return;
            _themeImageUrl = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(ThemeImageUrl)));
        }
    }

    public bool IsUpdateBackgroundRunning
    {
        get => _isUpdateBackgroundRunning;
        private set
        {
            if (_isUpdateBackgroundRunning == value) return;
            _isUpdateBackgroundRunning = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsUpdateBackgroundRunning)));
        }
    }

    private async Task LoadGameBackgroundsAsync(GameId? gameId)
    {
        if (gameId is null)
        {
            GameBackgrounds = null;
            CurrentGameBackground = null;
            BackgroundImageSource = DefaultBackground;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(BackgroundImageSource)));
            return;
        }

        IsUpdateBackgroundRunning = true;
        try
        {
            (var backgrounds, var selected) = await _backgroundService.GetGameBackgroundsAsync(gameId);
            GameBackgrounds = new ObservableCollection<GameBackgroundModel>(backgrounds);
            if (selected is not null)
            {
                int index = backgrounds.IndexOf(selected);
                if (index >= 0) await ChangeCurrentBackgroundIndexAsync(index);
            }
            else
            {
                CurrentGameBackground = null;
                BackgroundImageSource = DefaultBackground;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(BackgroundImageSource)));
            }
        }
        catch (Exception ex)
        {
            AppConfig.GetLogger<AppBackground>().LogError(ex, "Load game backgrounds for {GameId}", gameId);
        }
        finally
        {
            IsUpdateBackgroundRunning = false;
        }
    }

    public async Task ChangeCurrentBackgroundIndexAsync(int index)
    {
        if (GameBackgrounds is null || index < 0 || index >= GameBackgrounds.Count) return;
        GameBackgroundModel model = GameBackgrounds[index];
        if (ReferenceEquals(CurrentGameBackground, model)) return;

        string? url = model.GameBackground.Background?.Url;
        if (string.IsNullOrWhiteSpace(url)) return;

        string path = await _backgroundService.GetBackgroundFileAsync(url);
        BackgroundImageSource = new BitmapImage(new Uri(path));
        CurrentGameBackground = model;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(BackgroundImageSource)));
        SaveGameBackgroundSetting();
    }

    /// <summary>Reloads the selected custom or HoYoPlay background after a setting change.</summary>
    public async Task UpdateBackgroundAsync()
    {
        GameBackgrounds = null;
        CurrentGameBackground = null;
        ThemeImageUrl = null;
        if (CurrentGameId is null)
        {
            BackgroundImageSource = DefaultBackground;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(BackgroundImageSource)));
            return;
        }

        if (BackgroundService.TryGetCustomBgFilePath(CurrentGameId, out string? customPath))
        {
            if (BackgroundService.FileIsSupportedVideo(customPath))
            {
                throw new NotSupportedException("Linux video backgrounds require a Linux media backend; the saved file was kept unchanged.");
            }
            BackgroundImageSource = new BitmapImage(new Uri(customPath));
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(BackgroundImageSource)));
            return;
        }

        await LoadGameBackgroundsAsync(CurrentGameId);
    }

    private void SaveGameBackgroundSetting()
    {
        if (CurrentGameId is null || GameBackgrounds is null || CurrentGameBackground is null) return;
        int index = GameBackgrounds.IndexOf(CurrentGameBackground);
        string value = $"{index};{string.Join(';', GameBackgrounds.Select(item => $"{item.Id},{item.Type}"))}";
        AppConfig.SetGameBackground(CurrentGameId, value);
    }

    public Task CopyCurrentBackgroundAsync()
    {
        if (CurrentGameBackground?.GameBackground.Background?.Url is not string url)
            return Task.CompletedTask;
        return CopyBackgroundAsync(url);
    }

    private async Task CopyBackgroundAsync(string url)
    {
        string path = await _backgroundService.GetBackgroundFileAsync(url);
        var file = await Windows.Storage.StorageFile.GetFileFromPathAsync(path);
        ClipboardHelper.SetStorageItems(Windows.ApplicationModel.DataTransfer.DataPackageOperation.Copy, file);
    }

    public async Task SaveCurrentBackgroundAsync()
    {
        if (CurrentGameBackground?.GameBackground.Background?.Url is not string url) return;
        string source = await _backgroundService.GetBackgroundFileAsync(url);
        string? destination = await FileDialogHelper.OpenSaveFileDialogAsync(XamlRoot, Path.GetFileName(source));
        if (string.IsNullOrWhiteSpace(destination)) return;
        File.Copy(source, destination, overwrite: true);
        string? directory = Path.GetDirectoryName(destination);
        if (!string.IsNullOrWhiteSpace(directory))
        {
            var process = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("xdg-open")
            {
                UseShellExecute = false,
                ArgumentList = { directory },
            });
            process?.Dispose();
        }
    }

    public void PlayPauseVideo()
    {
        throw new NotSupportedException("Linux video backgrounds require a Linux media backend; image backgrounds remain available.");
    }
}
