package platform.app.joining

import kotlinx.serialization.Serializable

@Serializable
data class LessonPageWords(
    val title: String,
    val body: String,
)

@Serializable
data class LessonPage(
    val key: String,
    val icon: String,
    val texts: Map<String, LessonPageWords> = emptyMap(),
)

@Serializable
data class LessonQuestionWords(
    val question: String,
    val answers: List<String>,
)

@Serializable
data class LessonQuestion(
    val key: String,
    val texts: Map<String, LessonQuestionWords> = emptyMap(),
)

@Serializable
data class Lesson(
    val pages: List<LessonPage>,
    val questions: List<LessonQuestion>,
    val rightNeeded: Int,
)

@Serializable
data class WrongAnswer(
    val question: String,
    val why: Map<String, String> = emptyMap(),
)

@Serializable
data class LessonResult(
    val isPassed: Boolean,
    val right: Int,
    val rightNeeded: Int,
    val wrong: List<WrongAnswer> = emptyList(),
)

@Serializable
internal data class LessonAnswers(
    val answers: Map<String, Int>,
)
