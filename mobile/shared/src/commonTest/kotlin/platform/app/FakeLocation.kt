package platform.app

import kotlinx.coroutines.flow.MutableStateFlow
import platform.app.location.Access
import platform.app.location.LocationAccess

class FakeLocation(
    first: Access = Access.NotAsked,
    private val answer: Access = Access.Refused,
) : LocationAccess {
    override val state = MutableStateFlow(first)

    var asked = 0
        private set

    var opened = 0
        private set

    override fun refresh() = Unit

    override fun ask() {
        asked++
        state.value = answer
    }

    override fun openPhoneSettings() {
        opened++
    }
}
