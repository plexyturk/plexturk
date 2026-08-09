namespace CashDro.Client;

/// <summary>
/// Cashdro3WS bağlantı ayarları.
/// </summary>
public sealed class CashdroClientOptions
{
    /// <summary>Cihazın adresi, ör. https://192.168.1.50 (Cashdro3WS yolu otomatik eklenir).</summary>
    public required Uri BaseAddress { get; init; }

    /// <summary>Web servis kullanıcı adı (query string'de "name" olarak gider).</summary>
    public required string UserName { get; init; }

    /// <summary>Web servis şifresi (query string'de "password" olarak gider).</summary>
    public required string Password { get; init; }

    /// <summary>POS kimliği; cihaza "posid=pos-&lt;PosId&gt;" olarak iletilir.</summary>
    public required string PosId { get; init; }

    /// <summary>Kasiyer/operatör kimliği ("posuser").</summary>
    public required string PosUser { get; init; }

    /// <summary>
    /// CashDro cihazları çoğunlukla self-signed sertifika ile HTTPS sunar.
    /// Yerel ağda çalışırken true bırakılabilir; internet üzerinden asla kullanmayın.
    /// </summary>
    public bool AllowSelfSignedCertificates { get; init; } = true;

    /// <summary>askOperation durum sorgulama aralığı.</summary>
    public TimeSpan PollInterval { get; init; } = TimeSpan.FromMilliseconds(500);

    /// <summary>Tek bir HTTP çağrısı için zaman aşımı.</summary>
    public TimeSpan RequestTimeout { get; init; } = TimeSpan.FromSeconds(15);
}
