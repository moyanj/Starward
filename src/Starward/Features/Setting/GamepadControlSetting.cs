using Microsoft.UI.Xaml;

namespace Starward.Features.Setting;

/// <summary>
/// Keeps the upstream gamepad settings page visible while making the unavailable Windows
/// GameInput controls explicitly read-only on Linux. Persisted values are not rewritten.
/// </summary>
public sealed partial class GamepadControlSetting : PageBase
{
    public GamepadControlSetting() => InitializeComponent();

    public bool EnableGamepadController
    {
        get => false;
        set { }
    }

    public bool EnableGamepadSimulateInput
    {
        get => AppConfig.EnableGamepadSimulateInput;
        set { }
    }

    public int GamepadGuideButtonMode
    {
        get => AppConfig.GamepadGuideButtonMode;
        set { }
    }

    public string GamepadGuideButtonKeyText
    {
        get => AppConfig.GamepadGuideButtonMapKeys ?? string.Empty;
        set { }
    }

    public bool GamepadGuideButtonModeIsKeyboard => GamepadGuideButtonMode is 2;
    public bool GamepadGuideButtonKeyTextEditSuccess => false;
    public string GamepadGuideButtonKeyTextEditError => string.Empty;

    public int GamepadShareButtonMode
    {
        get => AppConfig.GamepadShareButtonMode;
        set { }
    }

    public string GamepadShareButtonKeyText
    {
        get => AppConfig.GamepadShareButtonMapKeys ?? string.Empty;
        set { }
    }

    public bool GamepadShareButtonModeIsKeyboard => GamepadShareButtonMode is 2;
    public bool GamepadShareButtonKeyTextEditSuccess => false;
    public string GamepadShareButtonKeyTextEditError => string.Empty;
}
