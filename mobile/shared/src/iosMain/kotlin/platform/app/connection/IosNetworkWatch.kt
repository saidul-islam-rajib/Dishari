package platform.app.connection

import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import platform.Network.nw_path_get_status
import platform.Network.nw_path_is_constrained
import platform.Network.nw_path_is_expensive
import platform.Network.nw_path_monitor_create
import platform.Network.nw_path_monitor_set_queue
import platform.Network.nw_path_monitor_set_update_handler
import platform.Network.nw_path_monitor_start
import platform.Network.nw_path_status_satisfied
import platform.darwin.dispatch_get_main_queue

class IosNetworkWatch : NetworkWatch {
    private val monitor = nw_path_monitor_create()
    private val current = MutableStateFlow(Network.None)

    override val state: StateFlow<Network> = current.asStateFlow()

    init {
        nw_path_monitor_set_queue(monitor, dispatch_get_main_queue())
        nw_path_monitor_set_update_handler(monitor) { path ->
            current.value =
                when {
                    nw_path_get_status(path) != nw_path_status_satisfied -> Network.None
                    nw_path_is_expensive(path) || nw_path_is_constrained(path) -> Network.Paid
                    else -> Network.Free
                }
        }
        nw_path_monitor_start(monitor)
    }
}
