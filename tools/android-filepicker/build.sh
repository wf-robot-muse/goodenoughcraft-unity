#!/bin/bash
# Compile the SAF file-picker fragment to a Unity Android plugin jar.
# Compile-time stubs for android.* / UnityPlayer are generated in a
# temp dir and NOT included in the jar; the device/Unity runtime
# provides the real classes.
set -euo pipefail
cd "$(dirname "$0")"
OUT="../../Assets/Plugins/Android/GoodEnoughCraftFilePicker.jar"
TMP="$(mktemp -d)"
trap 'rm -rf "$TMP"' EXIT
mkdir -p "$TMP/stubs/android/app" "$TMP/stubs/android/content" \
         "$TMP/stubs/android/database" "$TMP/stubs/android/net" \
         "$TMP/stubs/android/os" "$TMP/stubs/android/provider" \
         "$TMP/stubs/com/unity3d/player" "$TMP/classes"
cat > "$TMP/stubs/android/os/Bundle.java" <<'EOF'
package android.os; public class Bundle {}
EOF
cat > "$TMP/stubs/android/net/Uri.java" <<'EOF'
package android.net; public class Uri {}
EOF
cat > "$TMP/stubs/android/database/Cursor.java" <<'EOF'
package android.database;
public interface Cursor {
    boolean moveToFirst(); int getColumnIndex(String n);
    String getString(int i); void close();
}
EOF
cat > "$TMP/stubs/android/provider/OpenableColumns.java" <<'EOF'
package android.provider;
public interface OpenableColumns { String DISPLAY_NAME = "_display_name"; }
EOF
cat > "$TMP/stubs/android/content/Intent.java" <<'EOF'
package android.content;
import android.net.Uri;
public class Intent {
    public static final String ACTION_OPEN_DOCUMENT =
        "android.intent.action.OPEN_DOCUMENT";
    public static final String CATEGORY_OPENABLE =
        "android.intent.category.OPENABLE";
    public Intent(String action) {}
    public Intent addCategory(String c) { return this; }
    public Intent setType(String t) { return this; }
    public Uri getData() { return null; }
}
EOF
cat > "$TMP/stubs/android/content/ContentResolver.java" <<'EOF'
package android.content;
import android.database.Cursor;
import android.net.Uri;
import java.io.InputStream;
public class ContentResolver {
    public Cursor query(Uri u, String[] p, String s, String[] a,
                        String o) { return null; }
    public InputStream openInputStream(Uri u) { return null; }
}
EOF
cat > "$TMP/stubs/android/content/Context.java" <<'EOF'
package android.content;
import java.io.File;
public class Context {
    public ContentResolver getContentResolver() { return null; }
    public File getCacheDir() { return null; }
}
EOF
cat > "$TMP/stubs/android/app/FragmentManager.java" <<'EOF'
package android.app;
public class FragmentManager {
    public FragmentTransaction beginTransaction() { return null; }
}
EOF
cat > "$TMP/stubs/android/app/FragmentTransaction.java" <<'EOF'
package android.app;
public class FragmentTransaction {
    public FragmentTransaction add(Fragment f, String tag) { return this; }
    public FragmentTransaction remove(Fragment f) { return this; }
    public int commit() { return 0; }
}
EOF
cat > "$TMP/stubs/android/app/Activity.java" <<'EOF'
package android.app;
import android.content.Context;
public class Activity extends Context {
    public static final int RESULT_OK = -1;
    public void runOnUiThread(Runnable r) {}
    public FragmentManager getFragmentManager() { return null; }
}
EOF
cat > "$TMP/stubs/android/app/Fragment.java" <<'EOF'
package android.app;
import android.content.Intent;
import android.os.Bundle;
public class Fragment {
    public void onCreate(Bundle b) {}
    public void onActivityResult(int r, int c, Intent d) {}
    public Activity getActivity() { return null; }
    public FragmentManager getFragmentManager() { return null; }
    public void startActivityForResult(Intent i, int r) {}
}
EOF
cat > "$TMP/stubs/com/unity3d/player/UnityPlayer.java" <<'EOF'
package com.unity3d.player;
public class UnityPlayer {
    public static void UnitySendMessage(String go, String m,
                                        String arg) {}
}
EOF
find "$TMP/stubs" -name '*.java' > "$TMP/sources.txt"
echo "src/com/wf/robot/muse/gec/FilePickerFragment.java" >> "$TMP/sources.txt"
javac -source 8 -target 8 -nowarn -d "$TMP/classes" @"$TMP/sources.txt" 2>/dev/null \
  || javac -nowarn -d "$TMP/classes" @"$TMP/sources.txt"
mkdir -p "$(dirname "$OUT")"
# Only our class (and its inner classes) go in the jar.
(cd "$TMP/classes" && jar cf "$OLDPWD/$OUT" com/wf/robot/muse/gec)
echo "Wrote $OUT"
jar tf "$OUT"
