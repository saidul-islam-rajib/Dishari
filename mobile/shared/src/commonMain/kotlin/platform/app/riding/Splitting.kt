package platform.app.riding

import androidx.compose.foundation.layout.Box
import androidx.compose.runtime.Composable
import androidx.compose.ui.Modifier
import androidx.compose.ui.layout.Layout
import androidx.compose.ui.unit.Constraints

@Composable
fun Splitting(
    modifier: Modifier,
    first: @Composable () -> Unit,
    middle: @Composable () -> Unit,
    last: @Composable () -> Unit,
) = Layout(
    { listOf(first, middle, last).forEach { Box { it() } } },
    modifier,
) { (words, picture, foot), space ->
    val isWide = space.maxWidth > space.maxHeight
    val width = if (isWide) space.maxWidth / 2 else space.maxWidth
    val end = foot.measure(Constraints(minWidth = width, maxWidth = width, maxHeight = space.maxHeight))
    val start = words.measure(Constraints(maxWidth = width, maxHeight = space.maxHeight - end.height))
    val left = if (isWide) space.maxHeight else space.maxHeight - end.height - start.height
    val rest = picture.measure(Constraints.fixed(width, left))

    layout(space.maxWidth, space.maxHeight) {
        start.place(0, 0)
        rest.place(if (isWide) width else 0, if (isWide) 0 else start.height)
        end.place(0, space.maxHeight - end.height)
    }
}
