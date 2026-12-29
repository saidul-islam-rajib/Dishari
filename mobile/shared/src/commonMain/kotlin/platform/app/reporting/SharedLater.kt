package platform.app.reporting

class SharedLater(
    private val later: LaterSending,
) {
    private val asks = mutableMapOf<LaterSending, Boolean>()

    fun share(): LaterSending =
        object : LaterSending {
            override fun ask(onFreeNetworkOnly: Boolean) {
                asks[this] = onFreeNetworkOnly
                tell()
            }

            override fun rest() {
                asks -= this
                tell()
            }
        }

    private fun tell() = if (asks.isEmpty()) later.rest() else later.ask(onFreeNetworkOnly = asks.values.all { it })
}
