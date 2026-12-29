package platform.app

import platform.app.account.Contact
import platform.app.account.SignUpWays
import platform.app.settings.SettingValues
import kotlin.test.Test
import kotlin.test.assertEquals

class SignUpWaysTest {
    private fun ways(
        order: String = "WhatsApp, Sms, Email, Call",
        with: String = "Either",
        vararg open: String = arrayOf("whatsapp", "sms", "email"),
    ) = SignUpWays(
        SettingValues(
            mapOf("codes.order" to order, "accounts.sign_up_with" to with) + open.map { "codes.${it}_on" to "true" },
        ),
    )

    @Test
    fun the_first_open_way_decides_what_is_asked_first() {
        assertEquals(listOf(Contact.Number, Contact.Email), ways().contacts)
        assertEquals(listOf(Contact.Email, Contact.Number), ways("Email,WhatsApp,Sms,Call").contacts)
        assertEquals(listOf(Contact.Number), ways("Email,WhatsApp,Sms,Call", open = arrayOf("sms")).contacts)
    }

    @Test
    fun what_new_accounts_need_comes_first_and_the_other_stays_for_signing_in() {
        assertEquals(listOf(Contact.Email, Contact.Number), ways(with = "Email").contacts)
        assertEquals(listOf(Contact.Number, Contact.Email), ways("Email,WhatsApp,Sms,Call", with = "Number").contacts)
    }

    @Test
    fun ways_keep_the_order_of_the_admins() {
        assertEquals(listOf("Sms", "WhatsApp"), ways("Sms, WhatsApp, Email, Call").list(Contact.Number))
        assertEquals(listOf("Email"), ways().list(Contact.Email))
    }

    @Test
    fun a_way_that_is_new_or_off_is_not_offered_unless_it_is_on() {
        assertEquals(listOf("WhatsApp", "Sms"), ways("Pigeon, WhatsApp, Sms, Email, Call").list(Contact.Number))
        assertEquals(
            listOf("Pigeon"),
            ways("Pigeon, WhatsApp", open = arrayOf("pigeon")).list(Contact.Number),
        )
        assertEquals(emptyList(), ways(open = emptyArray()).contacts)
    }
}
