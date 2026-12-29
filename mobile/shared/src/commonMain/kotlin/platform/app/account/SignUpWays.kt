package platform.app.account

import platform.app.settings.SettingValues

enum class Contact {
    Number,
    Email,
}

class SignUpWays(
    settings: SettingValues,
) {
    private val open =
        settings
            .text("codes.order")
            .split(',')
            .map(String::trim)
            .filter { settings.isOpen(it) }
    private val wanted = Contact.entries.filter { settings.text("accounts.sign_up_with") in listOf(it.name, EITHER) }

    val contacts: List<Contact> =
        open.map(::findContact).distinct().sortedBy { it !in wanted }

    fun list(contact: Contact): List<String> = open.filter { findContact(it) == contact }

    private fun findContact(way: String) = if (way.equals(Contact.Email.name, true)) Contact.Email else Contact.Number

    private companion object {
        const val EITHER = "Either"

        fun SettingValues.isOpen(way: String): Boolean = all["codes.${way.lowercase()}_on"].toBoolean()
    }
}
