namespace PosSim.Core;

/// <summary>Bir cihazın tanıtım ve bağlantı bilgileri.</summary>
public sealed record DeviceInfo(
    DeviceKind Kind,
    string Name,
    string Vendor,
    string Transport,
    string StatusStyle,
    string Accent,
    string ScreenLabel);

/// <summary>
/// Simülasyondaki dört cihazın künyesi. "StatusStyle", POS'un cihaz durumunu
/// nasıl öğrendiğini anlatır — dört cihazın en belirgin protokol farkı budur.
/// </summary>
public static class DeviceCatalog
{
    public static readonly IReadOnlyList<DeviceInfo> All =
    [
        new(DeviceKind.CashDro, "CashDro", "Azkoyen",
            "HTTP GET · Cashdro3WS",
            "POS yoklar (askOperation)",
            "#2f7fd1", "CASHDRO 3"),

        new(DeviceKind.Glory, "Glory CI", "Glory Global",
            "WebSocket · socket.io + XML",
            "Cihaz bildirir (StatusChangeEvent)",
            "#c8102e", "CASHINFINITY CI-10"),

        new(DeviceKind.Cashmatic, "Cashmatic", "Cashmatic",
            "REST/JSON · Bearer token",
            "POS yoklar (ActiveTransaction)",
            "#00a37a", "CASHMATIC"),

        new(DeviceKind.Cashlogy, "Cashlogy", "Azkoyen",
            "TCP/ASCII · PayGate",
            "Ara durum yok (tek yanıt)",
            "#e08a1e", "PayGate"),
    ];

    public static DeviceInfo Get(DeviceKind kind) => All.First(d => d.Kind == kind);

    public static DeviceKind Parse(string name) =>
        Enum.TryParse<DeviceKind>(name, ignoreCase: true, out var kind)
            ? kind
            : throw new ArgumentException($"Bilinmeyen cihaz: {name}");
}
