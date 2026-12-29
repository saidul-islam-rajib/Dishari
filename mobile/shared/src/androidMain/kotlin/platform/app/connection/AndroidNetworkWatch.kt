package platform.app.connection

import android.content.Context
import android.net.ConnectivityManager
import android.net.NetworkCapabilities
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow

class AndroidNetworkWatch(
    context: Context,
) : NetworkWatch {
    private val manager = context.getSystemService(ConnectivityManager::class.java)
    private val current = MutableStateFlow(read(manager.getNetworkCapabilities(manager.activeNetwork)))

    override val state: StateFlow<Network> = current.asStateFlow()

    init {
        manager.registerDefaultNetworkCallback(
            object : ConnectivityManager.NetworkCallback() {
                override fun onCapabilitiesChanged(
                    network: android.net.Network,
                    networkCapabilities: NetworkCapabilities,
                ) {
                    current.value = read(networkCapabilities)
                }

                override fun onLost(network: android.net.Network) {
                    current.value = Network.None
                }
            },
        )
    }

    private fun read(capabilities: NetworkCapabilities?): Network =
        when {
            capabilities == null -> Network.None
            capabilities.hasCapability(NetworkCapabilities.NET_CAPABILITY_NOT_METERED) -> Network.Free
            else -> Network.Paid
        }
}
