namespace CondoPaymentManager.Core;

public static class PaymentAmount
{
    public const string Currency = "EUR";
    public const int Precision = 18;
    public const int Scale = 2;
    public const decimal MaxValue = 9_999_999_999_999_999.99m;

    public static bool IsValid(decimal amount) =>
        amount > 0 && amount <= MaxValue && decimal.Round(amount, Scale) == amount;
}
