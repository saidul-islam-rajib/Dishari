package platform.app.location

import kotlinx.coroutines.flow.StateFlow

enum class Access {
    Exact,
    Rough,
    NotAsked,
    Refused,
}

interface LocationAccess {
    val state: StateFlow<Access>

    fun refresh()

    fun ask()

    fun openPhoneSettings()
}
