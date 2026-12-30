using System.Diagnostics.Metrics;
using Platform.Accounts.Domain.Codes;
using Platform.Accounts.Domain.Phones;
using Platform.Application;
using Platform.Domain;

namespace Platform.Accounts.Application.Codes;

public sealed class CodeMeter
{
    public const string MeterName = "Platform.Accounts";
    public const string StoppedName = "platform.codes_stopped";

    private long _stopped;

    public CodeMeter(IMeterFactory meters)
    {
        ArgumentNullException.ThrowIfNull(meters);
        meters.Create(MeterName).CreateObservableCounter(StoppedName, () => Volatile.Read(ref _stopped));
    }

    public void CountStop() => Interlocked.Increment(ref _stopped);
}

public sealed class CodeAllowance(ICodeStore codes, CodeMeter meter, TimeProvider clock)
{
    private static readonly TimeSpan _countedPeriod = TimeSpan.FromHours(1);

    public async Task<Result<Unit>> CheckAsync(
        byte[] contactIndex,
        PhoneId phoneId,
        SettingValues values,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(values);
        await codes.WaitForTurnAsync(cancellationToken);
        var sent = await codes.CountSentAsync(contactIndex, phoneId, clock.GetUtcNow() - _countedPeriod, cancellationToken);

        if (sent.ToOne >= values.WholeNumber(AccountSettings.CodesPerHour))
        {
            return new Error(CodeErrorCodes.TooManyRequests, ErrorKind.Limited);
        }

        if (sent.ToAll >= values.WholeNumber(AccountSettings.AllCodesPerHour))
        {
            meter.CountStop();
            return new Error(CodeErrorCodes.TooManyRequests, ErrorKind.Limited);
        }

        return Unit.Value;
    }
}
