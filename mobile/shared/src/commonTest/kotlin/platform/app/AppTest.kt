package platform.app

import androidx.compose.ui.test.ExperimentalTestApi
import androidx.compose.ui.test.assertIsDisplayed
import androidx.compose.ui.test.assertIsNotSelected
import androidx.compose.ui.test.assertIsSelected
import androidx.compose.ui.test.hasClickAction
import androidx.compose.ui.test.hasText
import androidx.compose.ui.test.onNodeWithText
import androidx.compose.ui.test.performClick
import androidx.compose.ui.test.v2.runComposeUiTest
import kotlin.test.Test

@OptIn(ExperimentalTestApi::class)
class AppTest : ScreenTest() {
    @Test
    fun every_tab_opens_its_page() =
        runComposeUiTest {
            setContent { App(fakeDevice()) }

            listOf(
                "Account" to "Sign up or sign in to keep your trips and reports.",
                "Settings" to "Change how the app looks and warns you.",
                "Map" to "The road map comes here.",
            ).forEach { (tab, help) ->
                onNode(hasText(tab) and hasClickAction()).performClick().assertIsSelected()
                onNodeWithText(help).assertIsDisplayed()
            }
            onNode(hasText("Account") and hasClickAction()).assertIsNotSelected()
        }
}
