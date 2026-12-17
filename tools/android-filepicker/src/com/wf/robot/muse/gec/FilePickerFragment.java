package com.wf.robot.muse.gec;

import android.app.Activity;
import android.app.Fragment;
import android.content.Intent;
import android.database.Cursor;
import android.net.Uri;
import android.os.Bundle;
import android.provider.OpenableColumns;

import com.unity3d.player.UnityPlayer;

import java.io.File;
import java.io.FileOutputStream;
import java.io.InputStream;

/**
 * SAF file picker for GoodEnoughCraft Unity (Wade decision (e)
 * 2026-12-17). ACTION_OPEN_DOCUMENT lets the user pick a profile
 * zip or music file from any provider (Downloads, Drive, SD).
 * The document is copied into app cache so Unity can read it as
 * a plain file path; the path (or "" on cancel/error) is sent
 * back via UnitySendMessage. Compiled to
 * Assets/Plugins/Android/GoodEnoughCraftFilePicker.jar by
 * tools/android-filepicker/build.sh (stubs only at compile time;
 * real android.* classes come from the device at runtime).
 */
public class FilePickerFragment extends Fragment {
    private static final int REQUEST_PICK = 4711;
    private String gameObject;
    private String method;
    private String mime;

    public static void pick(final Activity activity, final String mime,
                            final String gameObject, final String method) {
        activity.runOnUiThread(new Runnable() {
            @Override public void run() {
                FilePickerFragment fragment = new FilePickerFragment();
                fragment.mime = mime;
                fragment.gameObject = gameObject;
                fragment.method = method;
                activity.getFragmentManager().beginTransaction()
                        .add(fragment, "gec-file-picker").commit();
            }
        });
    }

    @Override public void onCreate(Bundle savedInstanceState) {
        super.onCreate(savedInstanceState);
        Intent intent = new Intent(Intent.ACTION_OPEN_DOCUMENT);
        intent.addCategory(Intent.CATEGORY_OPENABLE);
        intent.setType(mime != null ? mime : "*/*");
        startActivityForResult(intent, REQUEST_PICK);
    }

    @Override public void onActivityResult(int requestCode,
            int resultCode, Intent data) {
        super.onActivityResult(requestCode, resultCode, data);
        String result = "";
        try {
            if (requestCode == REQUEST_PICK &&
                    resultCode == Activity.RESULT_OK &&
                    data != null && data.getData() != null) {
                result = copyToCache(data.getData());
            }
        } catch (Exception e) {
            result = "";
        }
        UnityPlayer.UnitySendMessage(gameObject, method, result);
        getFragmentManager().beginTransaction().remove(this).commit();
    }

    private String copyToCache(Uri uri) throws Exception {
        String name = "picked-file";
        Cursor cursor = getActivity().getContentResolver()
                .query(uri, null, null, null, null);
        if (cursor != null) {
            try {
                if (cursor.moveToFirst()) {
                    int idx = cursor.getColumnIndex(
                            OpenableColumns.DISPLAY_NAME);
                    if (idx >= 0 && cursor.getString(idx) != null) {
                        name = cursor.getString(idx);
                    }
                }
            } finally {
                cursor.close();
            }
        }
        // Sanitize: basename only, safe characters, length cap.
        name = new File(name).getName()
                .replaceAll("[^A-Za-z0-9._-]", "_");
        if (name.length() > 128) name = name.substring(0, 128);
        if (name.isEmpty()) name = "picked-file";
        File dir = new File(getActivity().getCacheDir(), "picked");
        if (!dir.exists()) dir.mkdirs();
        File out = new File(dir, name);
        InputStream in = getActivity().getContentResolver()
                .openInputStream(uri);
        FileOutputStream fos = new FileOutputStream(out);
        byte[] buffer = new byte[65536];
        long total = 0;
        int read;
        while ((read = in.read(buffer)) > 0) {
            total += read;
            if (total > 256L * 1024 * 1024) {
                fos.close();
                in.close();
                out.delete();
                return "";
            }
            fos.write(buffer, 0, read);
        }
        fos.close();
        in.close();
        return out.getAbsolutePath();
    }
}
