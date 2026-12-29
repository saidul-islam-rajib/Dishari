package platform.app.reporting

interface LaterSending {
    fun ask(onFreeNetworkOnly: Boolean)

    fun rest()
}

object NoLaterSending : LaterSending {
    override fun ask(onFreeNetworkOnly: Boolean) = Unit

    override fun rest() = Unit
}
