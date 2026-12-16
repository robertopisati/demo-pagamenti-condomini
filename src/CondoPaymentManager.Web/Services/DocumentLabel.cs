namespace CondoPaymentManager.Web.Services;

internal static class DocumentLabel
{
    public static string For(string? status, string? reason) => status switch
    {
        "Valid" => "Documento validato",
        "Invalid" when reason == "SignatureMissing" => "Firma digitale mancante",
        "Invalid" => "Validazione non superata",
        "Pending" => "In attesa di validazione",
        null => "Documento assente",
        _ => "Validazione non disponibile",
    };
}
