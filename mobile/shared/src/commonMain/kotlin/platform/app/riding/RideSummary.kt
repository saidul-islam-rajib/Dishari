package platform.app.riding

import kotlinx.serialization.Serializable

@Serializable
enum class Verdict { Right, Wrong }

data class RideSummary(
    val right: Int,
    val wrong: Int,
    val unchecked: Int,
    val missed: Int,
    val silent: Map<PassResult, Int>,
) {
    val warnings: Int get() = right + wrong + unchecked

    val rightlySilent: Int get() = silent.filterKeys { it != PassResult.Muted }.values.sum()
}

private val WARNED = setOf(PassResult.Warned, PassResult.WarnedLate)
private val MISSED = setOf(PassResult.NotGiven, PassResult.PositionUnsure)

fun RidePasses.summarize(): RideSummary {
    val warned = passes.filter { it.result in WARNED }

    return RideSummary(
        right = warned.count { it.verdict == Verdict.Right },
        wrong = warned.count { it.verdict == Verdict.Wrong },
        unchecked = warned.count { it.verdict == null },
        missed = passes.count { it.result in MISSED },
        silent =
            passes
                .filter { it.result !in WARNED && it.result !in MISSED }
                .groupingBy(Pass::result)
                .eachCount(),
    )
}
