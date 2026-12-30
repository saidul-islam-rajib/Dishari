package platform.app.joining

import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.runtime.Composable
import androidx.compose.runtime.collectAsState
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.autofill.ContentType
import platform.app.account.Problem
import platform.app.looks.parts.Action
import platform.app.looks.parts.ActionButton
import platform.app.looks.parts.Chips
import platform.app.looks.parts.Entry
import platform.app.looks.parts.Group
import platform.app.looks.parts.Page
import platform.app.shared.rememberWork
import platform.app.texts.LocalTexts

private const val LONGEST_CODE = 20

@Composable
internal fun DetailsPage(
    joining: Joining,
    rider: OwnRider?,
    onClose: () -> Unit,
    onDone: () -> Unit,
) {
    val texts = LocalTexts.current
    val work = rememberWork()
    val session by joining.parts.session.state
        .collectAsState()
    val cities = (listOfNotNull(rider?.city) + joining.info.cities).distinct()
    var city by rememberSaveable { mutableStateOf(cities.firstOrNull().orEmpty()) }
    var name by rememberSaveable {
        mutableStateOf(
            rider?.name ?: joining.book.person.value.name
                ?: session.account?.name.orEmpty(),
        )
    }
    var code by rememberSaveable { mutableStateOf(rider?.invitedBy.orEmpty()) }

    Page(
        title = texts.write(if (rider == null) "app.rider_join" else "app.rider_details"),
        help = texts.write("app.rider_join_help").takeIf { rider == null },
        back = Action(texts.write("app.back"), onClose),
        foot = {
            Problem(work)
            ActionButton(
                texts.write(if (rider == null) "app.continue" else "app.save"),
                {
                    work.start {
                        joining.book.save(city, name, code)
                        onDone()
                    }
                },
                Modifier.fillMaxWidth(),
                enabled = !work.isBusy && city.isNotEmpty() && name.isNotBlank(),
            )
        },
    ) {
        Group(texts.write("app.rider_city")) { Chips(cities, city, { it }) { city = it } }
        Entry(
            texts.write("app.rider_name"),
            name,
            content = ContentType.PersonFullName,
            help = texts.write("app.rider_name_help"),
        ) { name = it }
        Entry(texts.write("app.rider_code"), code) { code = it.take(LONGEST_CODE) }
    }
}
