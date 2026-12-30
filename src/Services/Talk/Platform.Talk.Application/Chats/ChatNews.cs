using Platform.Application;
using Platform.Domain;
using Platform.Talk.Domain.Chats;

namespace Platform.Talk.Application.Chats;

public sealed record ChatRide(Guid Id, Guid CustomerId, Guid RiderId);

public sealed class ChatNews(IChatStore chats, IChangeSignals changes, IIdentifierSource identifiers)
{
    public async Task BeginAsync(ChatRide ride, DateTimeOffset at, CancellationToken cancellationToken)
    {
        var (chat, subject) = await OpenAsync(ride, at, cancellationToken);

        if (subject.Begin(at))
        {
            chat.Begin(ride.Id);
        }

        await TellAsync(chat, cancellationToken);
    }

    public async Task EndAsync(ChatRide ride, DateTimeOffset at, CancellationToken cancellationToken)
    {
        var (chat, subject) = await OpenAsync(ride, at, cancellationToken);
        subject.End(at);

        if (!subject.IsRunning())
        {
            chat.End(ride.Id, at);
        }

        await TellAsync(chat, cancellationToken);
    }

    private async Task<(Chat Chat, ChatSubject Subject)> OpenAsync(ChatRide ride, DateTimeOffset at, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(ride);
        await chats.LockAsync(ride.CustomerId, cancellationToken);
        var chat = await chats.FindPairAsync(ride.CustomerId, ride.RiderId, cancellationToken);

        if (chat is null)
        {
            chat = new Chat(new ChatId(identifiers.Next()), ride.CustomerId, ride.RiderId, at);
            chats.Add(chat);
        }

        await chats.LockAsync(chat.Id.Value, cancellationToken);
        chat = await chats.FindAsync(chat.Id, cancellationToken) ?? chat;
        var subject = await chats.FindSubjectAsync(chat.Id, ride.Id, cancellationToken);

        if (subject is null)
        {
            subject = new ChatSubject(new ChatSubjectId(identifiers.Next()), SubjectKind.Ride, ride.Id, chat.Id);
            chats.Add(subject);
        }

        return (chat, subject);
    }

    private async Task TellAsync(Chat chat, CancellationToken cancellationToken)
    {
        await changes.TellAsync(chat.CustomerId, cancellationToken);
        await changes.TellAsync(chat.RiderId, cancellationToken);
    }
}
