plugins {
  alias(libs.plugins.kotlin.multiplatform) apply false
  alias(libs.plugins.kotlin.compose) apply false
  alias(libs.plugins.kotlin.serialization) apply false
  alias(libs.plugins.android.library) apply false
  alias(libs.plugins.android.application) apply false
  alias(libs.plugins.compose) apply false
  alias(libs.plugins.kover) apply false
}

val ktlint =
  configurations.create("ktlint") {
    attributes { attribute(Bundling.BUNDLING_ATTRIBUTE, objects.named(Bundling.SHADOWED)) }
  }

dependencies { ktlint(libs.ktlint) }

fun registerKtlint(
  name: String,
  vararg options: String,
) = tasks.register<JavaExec>(name) {
  group = "verification"
  mainClass = "com.pinterest.ktlint.Main"
  classpath = ktlint
  args(*options, "**/src/**/*.kt", "**/*.kts", "!**/build/**")
  jvmArgs("--add-opens=java.base/java.lang=ALL-UNNAMED")
}

registerKtlint("checkFormat")
registerKtlint("format", "--format")
