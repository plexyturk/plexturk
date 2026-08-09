namespace Glory.Client;

/// <summary>
/// Glory protokol sabitleri. Kaynak: Odoo 19 Community `pos_glory_cash` modülü
/// (LGPL); sayfa referansları Glory'nin resmî "IF Specification" dokümanına aittir.
/// </summary>
public static class GloryConstants
{
    /// <summary>StatusChangeNotification durum kodları (IF Specification p198).</summary>
    public static readonly IReadOnlyDictionary<int, string> Status = new Dictionary<int, string>
    {
        [0] = "INITIALIZING",
        [1] = "IDLE",
        [2] = "STARTING_PAYMENT",
        [3] = "WAITING_PAYMENT",
        [4] = "COUNTING",
        [5] = "DISPENSING",
        [6] = "WAITING_CASH_IN_REMOVE",
        [7] = "WAITING_CASH_OUT_REMOVE",
        [8] = "RESETTING",
        [9] = "CANCELLING",
        [10] = "CALCULATING_CHANGE",
        [11] = "DEPOSIT_CANCEL",
        [12] = "COLLECTING",
        [13] = "ERROR",
        [14] = "UPLOAD_FIRMWARE",
        [15] = "READING_LOG",
        [16] = "WAITING_REPLENISHMENT",
        [17] = "COUNTING_REPLENISHMENT",
        [18] = "UNLOCKING",
        [19] = "WAITING_INVENTORY",
        [20] = "FIXED_DEPOSIT",
        [21] = "FIXED_DISPENSE",
        [22] = "WAITING_DISPENSE",
        [23] = "WAITING_CANCEL",
        [24] = "CATEGORY2_NOTE",
        [25] = "WAITING_DEPOSIT",
        [26] = "WAITING_COFT_REMOVAL",
        [27] = "SEALING",
        [30] = "WAITING_ERROR_RECOVERY",
        [40] = "PROGRAM_BUSY",
        [41] = "WAITING_UPDATE",
    };

    /// <summary>XML yanıtlarındaki result attribute kodları (IF Specification p51).</summary>
    public static readonly IReadOnlyDictionary<int, string> Result = new Dictionary<int, string>
    {
        [0] = "SUCCESS",
        [1] = "CANCEL",
        [2] = "RESET",
        [3] = "OCCUPIED_BY_OTHER",
        [4] = "OCCUPATION_NOT_AVAILABLE",
        [5] = "NOT_OCCUPIED",
        [6] = "DESIGNATION_SHORTAGE",
        [9] = "CANCEL_CHANGE_SHORTAGE",
        [10] = "CHANGE_SHORTAGE",
        [11] = "EXCLUSIVE_ERROR",
        [12] = "CHANGE_INCONSISTENCY",
        [13] = "AUTO_RECOVERY_FAILURE",
        [15] = "USER_AUTHENTICATION_FAILURE",
        [16] = "NUMBER_OF_SESSION_OVER",
        [17] = "OCCUPIED_BY_SELF",
        [20] = "SESSION_NOT_AVAILABLE",
        [21] = "INVALID_SESSION",
        [22] = "SESSION_TIMEOUT",
        [26] = "MANUAL_DEPOSIT_DISAGREEMENT",
        [32] = "VERIFY_COLLECT_FAILED",
        [33] = "ILLEGAL_DENOMINATION",
        [34] = "STACKER_CAPACITY_SHORTAGE",
        [35] = "CI_SERVER_COMMUNICATION_ERROR",
        [36] = "NUMBER_OF_REGISTRATION_OVER",
        [40] = "INVALID_CASSETTE_NUMBER",
        [41] = "IMPROPER_CASSETTE",
        [43] = "EXCHANGE_RATE_ERROR",
        [44] = "COUNTED_CATEGORY_2_3",
        [45] = "UPPER_LIMIT_AMOUNT_OVER",
        [46] = "PASSWORD_EXPIRED",
        [96] = "DUPLICATE_TRANSACTION",
        [98] = "PARAMETER_ERROR",
        [99] = "PROGRAM_ERROR",
        [100] = "DEVICE_ERROR",
    };

    /// <summary>Envanterdeki kupür doluluk durumları (IF Specification p77).</summary>
    public static readonly IReadOnlyDictionary<int, string> CurrencyStatus = new Dictionary<int, string>
    {
        [0] = "EMPTY",
        [1] = "NEAR_EMPTY",
        [2] = "EXIST",
        [3] = "NEAR_FULL",
        [4] = "FULL",
        [21] = "MISSING",
        [22] = "NA",
    };

    public static string ResultName(int code) =>
        Result.TryGetValue(code, out var name) ? name : $"UNKNOWN_STATUS_{code}";

    public static string StatusName(int code) =>
        Status.TryGetValue(code, out var name) ? name : $"UNKNOWN_{code}";
}
