import groovy.json.JsonSlurper

plugins {
  alias(libs.plugins.android.application)
  alias(libs.plugins.kotlin.compose)
}

fun readConfig(name: String) =
  JsonSlurper().parseText(
    providers.fileContents(layout.settingsDirectory.file("../config/$name.json")).asText.get(),
  ) as Map<*, *>

val branding = readConfig("branding")
val app = readConfig("app")
val design = readConfig("design")

android {
  namespace = "platform.app.android"
  compileSdk {
    version =
      release(
        libs.versions.compileSdk
          .get()
          .toInt(),
      ) {
        minorApiLevel =
          libs.versions.compileSdkMinor
            .get()
            .toInt()
      }
  }

  defaultConfig {
    applicationId = branding["appId"] as String
    minSdk =
      libs.versions.minSdk
        .get()
        .toInt()
    targetSdk =
      libs.versions.targetSdk
        .get()
        .toInt()
    versionName = app["version"] as String
    versionCode = providers.environmentVariable("BUILD_NUMBER").map(String::toInt).getOrElse(1)
    manifestPlaceholders["googleMapsKey"] = providers.environmentVariable("GOOGLE_MAPS_ANDROID_KEY").getOrElse("")
    resValue("string", "app_name", branding["name"] as String)
    val light = (design["colors"] as Map<*, *>)["light"] as Map<*, *>
    mapOf("icon_back" to "mainDeep", "icon_sign" to "warn", "icon_road" to "onWarn").forEach { (name, color) ->
      resValue("color", name, light[color] as String)
    }
  }

  buildFeatures {
    compose = true
    resValues = true
  }

  buildTypes {
    release {
      isMinifyEnabled = true
      isShrinkResources = true
    }
  }

  compileOptions {
    sourceCompatibility = JavaVersion.toVersion(libs.versions.jvm.get())
    targetCompatibility = JavaVersion.toVersion(libs.versions.jvm.get())
  }

  if (providers.environmentVariable("EMERGENCY_SMS").orNull.toBoolean()) {
    sourceSets.getByName("release").manifest.srcFile("src/sms/AndroidManifest.xml")
  }

  lint { warningsAsErrors = true }

  testOptions { unitTests.isIncludeAndroidResources = true }
}

dependencies {
  implementation(project(":shared"))
  implementation(libs.activity.compose)
  implementation(libs.coroutines.core)
  testImplementation(libs.play.services.location)
  testImplementation(libs.io.core)
  testImplementation(libs.robolectric)
  testImplementation(libs.junit)
  testImplementation(libs.android.compose.test)
  debugImplementation(libs.android.compose.test.manifest)
}
