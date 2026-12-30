using System.Reflection;

namespace Platform.Payments.Domain;

public static class PaymentsDomain
{
    public static Assembly Assembly { get; } = typeof(PaymentsDomain).Assembly;
}
