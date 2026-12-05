// Serves the feedback screenshot to the app the tester picks in the share sheet (Client/Feedback.cs Share), from the
// game's OWN cache, so nothing lands in the phone's Pictures folder or the gallery (privacy review, stages 17+18).
// A minimal read-only provider for one file, like SigilboundApkProvider: no androidx, no XML resources, not exported;
// the share intent grants the receiving app read access to this one URI only (FLAG_GRANT_READ_URI_PERMISSION).
// Declared in the manifest by Editor/AndroidShareProvider.cs (authority <package>.sbshare), in tester AND store builds.
// It adds no permission.
package com.sigilbound.feedback;

import android.content.ContentProvider;
import android.content.ContentValues;
import android.database.Cursor;
import android.database.MatrixCursor;
import android.net.Uri;
import android.os.ParcelFileDescriptor;
import android.provider.OpenableColumns;

import java.io.File;
import java.io.FileNotFoundException;

public final class SigilboundShareProvider extends ContentProvider {
    static final String FILE = "feedback-share.jpg";

    // Unity's temporaryCachePath is the external app cache on most phones (still private to the app on Android 10+,
    // and never indexed by the gallery); fall back to the internal cache.
    File shot() {
        File ext = getContext().getExternalCacheDir();
        if (ext != null) { File f = new File(ext, FILE); if (f.exists()) return f; }
        return new File(getContext().getCacheDir(), FILE);
    }

    @Override public boolean onCreate() { return true; }

    @Override public String getType(Uri uri) { return "image/jpeg"; }

    @Override
    public ParcelFileDescriptor openFile(Uri uri, String mode) throws FileNotFoundException {
        if (!FILE.equals(uri.getLastPathSegment())) throw new FileNotFoundException(uri.toString());   // this one file only
        File f = shot();
        if (!f.exists()) throw new FileNotFoundException(FILE);
        return ParcelFileDescriptor.open(f, ParcelFileDescriptor.MODE_READ_ONLY);
    }

    @Override
    public Cursor query(Uri uri, String[] projection, String selection, String[] args, String sort) {
        File f = shot();
        MatrixCursor c = new MatrixCursor(new String[] { OpenableColumns.DISPLAY_NAME, OpenableColumns.SIZE });
        c.addRow(new Object[] { "sigilbound-feedback.jpg", f.exists() ? f.length() : 0 });
        return c;
    }

    @Override public Uri insert(Uri uri, ContentValues values) { return null; }
    @Override public int delete(Uri uri, String selection, String[] args) { return 0; }
    @Override public int update(Uri uri, ContentValues values, String selection, String[] args) { return 0; }
}
