using System.Globalization;

namespace CondoPaymentManager.Web.Services;

internal static class Display
{
    private static readonly CultureInfo Italian = CultureInfo.GetCultureInfo("it-IT");
    public static IReadOnlyList<string> PaymentStatuses { get; } = ["Authorized", "Processing", "Executed", "Failed", "Unknown"];

    public static string Money(decimal amount) => amount.ToString("C", Italian);
    public static string Date(DateOnly date) => date.ToString("dd/MM/yyyy", Italian);
    public static string Time(DateTimeOffset date) => date.ToUniversalTime().ToString("dd/MM/yyyy HH:mm 'UTC'", Italian);

    public static string Status(string status) => status switch
    {
        "Authorized" => "Autorizzato",
        "Processing" => "In elaborazione",
        "Executed" => "Eseguito",
        "Failed" => "Rifiutato",
        "Unknown" => "Esito incerto",
        _ => "Stato non riconosciuto",
    };

    public static string Event(PaymentHistoryItem item) => item.EventType switch
    {
        "Authorized" => "Autorizzazione",
        "PaymentProcessingStarted" => "Avvio elaborazione",
        "PaymentExecuted" when item.PreviousStatus == "Unknown" => "Riconciliazione: esecuzione confermata",
        "PaymentFailed" when item.PreviousStatus == "Unknown" => "Riconciliazione: rifiuto confermato",
        "PaymentExecuted" => "Esecuzione confermata",
        "PaymentFailed" => "Rifiuto confermato",
        "PaymentOutcomeUnknown" => "Esito da verificare",
        "PaymentLookupInconclusive" => "Verifica dell’esito inconcludente",
        _ => "Evento di pagamento",
    };
}
