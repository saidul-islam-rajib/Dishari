using System.Reflection;
using System.Text.Json;
using Platform.Identity.Application.Lessons;
using Platform.Identity.Domain.Lessons;

namespace Platform.Identity.Infrastructure.Lessons;

internal sealed class LessonFile : ILessonBook
{
    private const string Resource = "lesson.json";

    public LessonFile()
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(Resource)!;
        Lesson = JsonSerializer.Deserialize<Lesson>(stream, JsonSerializerOptions.Web)!;
    }

    public Lesson Lesson { get; }
}
