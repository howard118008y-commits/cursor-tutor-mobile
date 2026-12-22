buildscript {
    dependencies {
        // Android 工具內建的 Kotlin 比較舊，指定新一點的，才讀得懂新版的畫面套件。
        classpath("org.jetbrains.kotlin:kotlin-gradle-plugin:2.4.21")
    }
}

plugins {
    id("com.android.application") version "9.5.3" apply false
    id("org.jetbrains.kotlin.plugin.compose") version "2.4.21" apply false
}
