package platform.app.connection

import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow

enum class Network {
    None,
    Paid,
    Free,
}

interface NetworkWatch {
    val state: StateFlow<Network>
}

object SteadyNetwork : NetworkWatch {
    override val state = MutableStateFlow(Network.Free).asStateFlow()
}
