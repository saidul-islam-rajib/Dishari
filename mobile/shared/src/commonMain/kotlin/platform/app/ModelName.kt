package platform.app

private const val LONGEST = 64

fun nameModel(
    maker: String?,
    model: String?,
): String? {
    val kind = model.orEmpty().trim()
    val brand = maker.orEmpty().trim()
    val name = if (kind.startsWith(brand, ignoreCase = true)) kind else "$brand $kind"
    return name.take(LONGEST).trim().takeIf { kind.isNotEmpty() }
}
