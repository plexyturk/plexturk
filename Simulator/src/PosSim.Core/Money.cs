namespace PosSim.Core;

/// <summary>Simülasyondaki dört nakit cihazı.</summary>
public enum DeviceKind
{
    CashDro,
    Glory,
    Cashmatic,
    Cashlogy,
}

/// <summary>Euro kupürleri (tam sayı cent).</summary>
public static class Euro
{
    /// <summary>Banknotlar — büyükten küçüğe.</summary>
    public static readonly long[] Notes = [5000, 2000, 1000, 500];

    /// <summary>Madeni paralar — büyükten küçüğe.</summary>
    public static readonly long[] Coins = [200, 100, 50, 20, 10, 5, 2, 1];

    /// <summary>Tüm kupürler, büyükten küçüğe.</summary>
    public static readonly long[] All = [.. Notes, .. Coins];

    public static bool IsCoin(long value) => value < 500;

    public static string Format(long cents) =>
        (cents / 100m).ToString("0.00", System.Globalization.CultureInfo.GetCultureInfo("tr-TR")) + " €";
}

/// <summary>Para üstü planındaki tek kupür kalemi.</summary>
public sealed record ChangeItem(long Value, int Count);

/// <summary>
/// Para üstü planı: hangi kupürden kaç adet verilecek, toplam ne kadar
/// verilebiliyor ve ne kadarı verilemiyor.
/// </summary>
public sealed record ChangePlan(IReadOnlyList<ChangeItem> Items, long Dispensed, long NotDispensed)
{
    public static readonly ChangePlan Empty = new([], 0, 0);

    /// <summary>Kasa para üstünün tamamını veremedi mi (CHANGE_SHORTAGE / notDispensed).</summary>
    public bool IsShort => NotDispensed > 0;
}

/// <summary>
/// Bir cihazın kasasındaki kupür envanteri. Gerçek cihazlarda olduğu gibi
/// para üstü buradan verilir ve müşterinin attığı para buraya eklenir.
/// </summary>
public sealed class CashInventory
{
    private readonly Dictionary<long, int> _pieces;

    private CashInventory(Dictionary<long, int> pieces) => _pieces = pieces;

    /// <summary>Dolu bir kasa: her banknottan 15, her madeni paradan 40 adet.</summary>
    public static CashInventory CreateDefault()
    {
        var pieces = new Dictionary<long, int>();
        foreach (var value in Euro.All)
            pieces[value] = Euro.IsCoin(value) ? 40 : 15;
        return new CashInventory(pieces);
    }

    public IReadOnlyDictionary<long, int> Pieces => _pieces;

    public int PiecesOf(long value) => _pieces.GetValueOrDefault(value);

    public long Total => _pieces.Sum(p => p.Key * p.Value);

    public void Add(long value, int count)
    {
        if (!_pieces.ContainsKey(value))
            return;
        _pieces[value] += count;
    }

    /// <summary>
    /// Kasayı para üstü veremez hale getirir: küçük kupürler boşaltılır,
    /// yalnızca 50 € ve 20 € banknot kalır. "Para üstü yetersiz" senaryosu
    /// bu şekilde gerçekçi biçimde kendiliğinden oluşur.
    /// </summary>
    public void DrainSmallDenominations()
    {
        foreach (var value in Euro.All)
        {
            if (value < 2000)
                _pieces[value] = 0;
        }
    }

    /// <summary>
    /// Para üstü planını hesaplar (envanteri değiştirmez). Gerçek cihazlardaki
    /// gibi büyükten küçüğe açgözlü dağıtım yapar; kupür yetmezse kalan tutar
    /// NotDispensed olarak raporlanır — kasiyerin elden vermesi gereken fark.
    /// </summary>
    public ChangePlan PlanChange(long amount)
    {
        if (amount <= 0)
            return ChangePlan.Empty;

        var items = new List<ChangeItem>();
        var remaining = amount;

        foreach (var value in Euro.All)
        {
            if (value > remaining)
                continue;
            var available = _pieces.GetValueOrDefault(value);
            if (available == 0)
                continue;

            var count = (int)Math.Min(remaining / value, available);
            if (count == 0)
                continue;

            items.Add(new ChangeItem(value, count));
            remaining -= count * value;
        }

        return new ChangePlan(items, amount - remaining, remaining);
    }

    /// <summary>Planı kasaya uygular: verilen kupürler envanterden düşülür.</summary>
    public void Apply(ChangePlan plan)
    {
        foreach (var item in plan.Items)
            _pieces[item.Value] = Math.Max(0, _pieces[item.Value] - item.Count);
    }
}
