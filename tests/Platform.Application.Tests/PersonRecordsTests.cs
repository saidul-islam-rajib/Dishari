namespace Platform.Application.Tests;

public sealed class PersonRecordsTests
{
    private sealed record Person(string Name) : IPersonRecord;

    [Fact]
    public void People_are_counted_alone_in_lists_and_in_pages()
    {
        var salma = new Person("Salma");

        PersonRecords.CountIn(salma).ShouldBe(1);
        PersonRecords.CountIn(new object[] { salma, "text", salma }).ShouldBe(2);
        PersonRecords.CountIn(new Page<Person>([salma, salma, salma], HasMore: true)).ShouldBe(3);
        PersonRecords.CountIn(new Page<Person>([], HasMore: false)).ShouldBe(0);
        PersonRecords.CountIn(new Page<string>(["text"], HasMore: false)).ShouldBe(0);
        PersonRecords.CountIn("Salma").ShouldBe(0);
        PersonRecords.CountIn(null).ShouldBe(0);
    }
}
