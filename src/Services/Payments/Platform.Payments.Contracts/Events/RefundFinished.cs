namespace Platform.Payments.Contracts.Events;

public sealed record RefundFinished(
    string Kind, Guid OrderId, Guid PersonId, Guid RefundId, long Paisa, bool GoesToPayouts, DateTimeOffset FinishedAt);
