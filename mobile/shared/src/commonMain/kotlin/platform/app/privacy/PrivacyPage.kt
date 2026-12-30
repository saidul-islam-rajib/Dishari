package platform.app.privacy

import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.runtime.Composable
import androidx.compose.runtime.collectAsState
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.text.input.KeyboardType
import platform.app.Device
import platform.app.Parts
import platform.app.accident.ShareSheet
import platform.app.account.Account
import platform.app.account.Problem
import platform.app.looks.parts.Action
import platform.app.looks.parts.ActionButton
import platform.app.looks.parts.ButtonKind
import platform.app.looks.parts.Entry
import platform.app.looks.parts.Group
import platform.app.looks.parts.Help
import platform.app.looks.parts.ListRow
import platform.app.looks.parts.Notice
import platform.app.looks.parts.Page
import platform.app.looks.parts.RowList
import platform.app.looks.parts.Tone
import platform.app.looks.parts.Words
import platform.app.looks.parts.Wrong
import platform.app.settings.SettingValues
import platform.app.settings.SharedChoices
import platform.app.shared.rememberWork
import platform.app.support.TalkState
import platform.app.texts.LocalTexts

const val PRIVACY_ICON = "shield-check"
internal const val JSON_FILE = "application/json"
private const val LONGEST_CODE = 10

@Composable
fun PrivacyPage(
    device: Device,
    parts: Parts,
    settings: SettingValues,
    language: String,
    onClose: () -> Unit,
) {
    val texts = LocalTexts.current
    val session by parts.session.state.collectAsState()
    val talks by parts.talks.talks.collectAsState()
    var isLeaving by rememberSaveable { mutableStateOf(false) }
    val account = session.account.takeIf { session.isSignedIn }

    if (isLeaving && account != null) {
        ClosePage(parts.ownData, account, talks.count { it.ticket.state != TalkState.Closed }, language) {
            parts.ownData.stay()
            isLeaving = false
        }
        return
    }

    Page(
        title = texts.write("app.privacy"),
        help = texts.write("app.privacy_help"),
        back = Action(texts.write("app.back"), onClose),
    ) {
        Group(texts.write("app.privacy_choices"), help = texts.write("app.privacy_choices_help")) {
            SharedChoices(device, parts, language)
        }
        Group(texts.write("app.privacy_kept")) {
            RowList(parts.privacy.kept) { thing ->
                ListRow(
                    texts.write("app.kept.${thing.key}"),
                    help =
                        texts.write("app.kept.${thing.key}.why") + "\n" +
                            texts.write(
                                "app.kept.${thing.key}.until",
                                mapOf("days" to thing.days?.let(settings::wholeNumber).toString()),
                            ),
                )
            }
        }
        if (account == null) {
            Help(texts.write("app.privacy_sign_in"))
            return@Page
        }
        OwnFile(parts.ownData, device.share)
        ActionButton(
            texts.write("app.close_account"),
            { isLeaving = true },
            Modifier.fillMaxWidth(),
            ButtonKind.Plain,
        )
    }
}

@Composable
private fun OwnFile(
    data: OwnData,
    share: ShareSheet,
) {
    val texts = LocalTexts.current
    val work = rememberWork()
    var hasFailed by remember { mutableStateOf(false) }
    val name = texts.write("app.own_data")

    Group(name, help = texts.write("app.own_data_help")) {
        Problem(work)
        if (hasFailed) Wrong(texts.write("app.own_data_no_app"))
        ActionButton(
            texts.write(if (work.isBusy) "app.own_data_collecting" else "app.own_data_get"),
            {
                work.start {
                    hasFailed = false
                    hasFailed = !share.open(name, name, listOf(data.collect()), JSON_FILE)
                }
            },
            Modifier.fillMaxWidth(),
            ButtonKind.Quiet,
            enabled = !work.isBusy,
        )
    }
}

@Composable
private fun ClosePage(
    data: OwnData,
    account: Account,
    openTalks: Int,
    language: String,
    onStay: () -> Unit,
) {
    val texts = LocalTexts.current
    val requestId by data.requestId.collectAsState()
    val work = rememberWork(requestId)
    var code by rememberSaveable(requestId) { mutableStateOf("") }

    Page(title = texts.write("app.close_account"), back = Action(texts.write("app.back"), onStay)) {
        Notice(texts.write("app.close_account_warning"), tone = Tone.Warn, icon = "triangle-alert")
        Words(texts.write("app.close_account_goes"))
        Words(texts.write("app.close_account_stays"))
        if (openTalks > 0) Words(texts.write("app.close_account_talks", mapOf("count" to openTalks)))

        if (requestId != null) {
            Help(texts.write("app.close_account_code", mapOf("address" to (account.number ?: account.email))))
            Entry(texts.write("app.code"), code, keyboard = KeyboardType.Number) {
                code = it.filter(Char::isDigit).take(LONGEST_CODE)
            }
        }
        Problem(work)
        if (requestId == null) {
            ActionButton(
                texts.write("app.send_code"),
                { work.start { data.askToClose(account, language) } },
                Modifier.fillMaxWidth(),
                enabled = !work.isBusy,
            )
        } else {
            ActionButton(
                texts.write("app.close_account_now"),
                { work.start { data.close(code) } },
                Modifier.fillMaxWidth(),
                ButtonKind.Bad,
                enabled = !work.isBusy && code.isNotEmpty(),
            )
        }
        ActionButton(
            texts.write("app.close_account_stay"),
            onStay,
            Modifier.fillMaxWidth(),
            ButtonKind.Quiet,
            enabled = !work.isBusy,
        )
    }
}
