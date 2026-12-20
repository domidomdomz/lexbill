namespace LexBill.Api.Domain.Billing;

public readonly record struct Money(decimal Amount) : IComparable<Money>
{
    public const int StorageScale = 4;
    public const int DisplayScale = 2;

    public static readonly Money Zero = new(0m);

    public static decimal RoundCurrency(decimal value) =>
        Math.Round(value, DisplayScale, MidpointRounding.AwayFromZero);

    public static decimal RoundStorage(decimal value) =>
        Math.Round(value, StorageScale, MidpointRounding.AwayFromZero);

    public static Money From(decimal amount) => new(RoundStorage(amount));

    public static Money Multiply(decimal quantity, decimal unitPrice) =>
        new(RoundCurrency(quantity * unitPrice));

    public Money RoundToCents() => new(RoundCurrency(Amount));

    public int CompareTo(Money other) => Amount.CompareTo(other.Amount);

    public static Money operator +(Money left, Money right) => new(RoundStorage(left.Amount + right.Amount));
    public static Money operator -(Money left, Money right) => new(RoundStorage(left.Amount - right.Amount));
    public static Money operator -(Money value) => new(-value.Amount);
    public static bool operator <(Money left, Money right) => left.Amount < right.Amount;
    public static bool operator <=(Money left, Money right) => left.Amount <= right.Amount;
    public static bool operator >(Money left, Money right) => left.Amount > right.Amount;
    public static bool operator >=(Money left, Money right) => left.Amount >= right.Amount;
}
