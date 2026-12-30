using System.Security.Cryptography;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace Starward;

public static partial class AppConfig
{
    public static readonly JsonSerializerOptions JsonSerializerOptions = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public static Guid DeviceId { get; private set; }
    public static Guid SessionId { get; private set; } = Guid.CreateVersion7();

    public static Uri EmojiPaimon { get; } = new("ms-appx:///Assets/Image/UI_EmotionIcon5.png");
    public static Uri EmojiPom { get; } = new("ms-appx:///Assets/Image/20008.png");
    public static Uri EmojiAI { get; } = new("ms-appx:///Assets/Image/bdfd19c3bdad27a395890755bb60b162.png");
    public static Uri EmojiBangboo { get; } = new("ms-appx:///Assets/Image/pamu.db6c2c7b.png");

    static AppConfig()
    {
        DeviceId = new(MD5.HashData(System.Text.Encoding.UTF8.GetBytes($"{ReadMachineId()}{Environment.MachineName}")));
    }
}
