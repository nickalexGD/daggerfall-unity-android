package net.dfworkshop.dfu;

import android.content.ContentProvider;
import android.content.ContentValues;
import android.content.Context;
import android.content.pm.ProviderInfo;
import android.database.Cursor;
import android.database.MatrixCursor;
import android.net.Uri;
import android.os.ParcelFileDescriptor;
import android.provider.OpenableColumns;
import android.webkit.MimeTypeMap;

import java.io.File;
import java.io.FileNotFoundException;

/**
 * Minimal FileProvider-compatible ContentProvider for APK installs.
 * Avoids a hard dependency on androidx.core at build time.
 * Allowed roots are hardcoded (cache/files/external-cache/external-files)
 * so no Assets/Plugins/Android/res XML paths are required (Unity 2022+).
 */
public class ApkFileProvider extends ContentProvider
{
    private static final String[] COLUMNS = { OpenableColumns.DISPLAY_NAME, OpenableColumns.SIZE };
    private String authority;
    private File rootCache;
    private File rootFiles;
    private File rootExtCache;
    private File rootExtFiles;

    @Override
    public boolean onCreate()
    {
        Context context = getContext();
        if (context == null)
            return false;

        rootCache = context.getCacheDir();
        rootFiles = context.getFilesDir();
        rootExtCache = context.getExternalCacheDir();
        rootExtFiles = context.getExternalFilesDir(null);
        return true;
    }

    @Override
    public void attachInfo(Context context, ProviderInfo info)
    {
        super.attachInfo(context, info);
        if (info.exported)
            throw new SecurityException("ApkFileProvider must not be exported");
        if (!info.grantUriPermissions)
            throw new SecurityException("ApkFileProvider must grant URI permissions");
        authority = info.authority;
    }

    public static Uri getUriForFile(Context context, String authority, File file)
    {
        try
        {
            String path = file.getCanonicalPath();
            return new Uri.Builder()
                .scheme("content")
                .authority(authority)
                .encodedPath(Uri.encode(path, "/"))
                .build();
        }
        catch (Exception e)
        {
            throw new IllegalArgumentException("Failed to resolve file path", e);
        }
    }

    private File fileForUri(Uri uri) throws FileNotFoundException
    {
        String path = Uri.decode(uri.getEncodedPath());
        if (path == null || path.length() == 0)
            throw new FileNotFoundException("Missing path");

        File file = new File(path);
        try
        {
            String canonical = file.getCanonicalPath();
            if (!isUnderAllowedRoot(canonical))
                throw new SecurityException("Blocked path outside provider roots: " + canonical);
            file = new File(canonical);
        }
        catch (SecurityException se)
        {
            throw se;
        }
        catch (Exception e)
        {
            throw new FileNotFoundException(e.getMessage());
        }

        if (!file.exists())
            throw new FileNotFoundException(file.getAbsolutePath());
        return file;
    }

    private boolean isUnderAllowedRoot(String canonical)
    {
        return startsWithRoot(canonical, rootCache)
            || startsWithRoot(canonical, rootFiles)
            || startsWithRoot(canonical, rootExtCache)
            || startsWithRoot(canonical, rootExtFiles);
    }

    private static boolean startsWithRoot(String canonical, File root)
    {
        if (root == null)
            return false;
        try
        {
            String rootPath = root.getCanonicalPath();
            return canonical.equals(rootPath) || canonical.startsWith(rootPath + File.separator);
        }
        catch (Exception e)
        {
            return false;
        }
    }

    @Override
    public ParcelFileDescriptor openFile(Uri uri, String mode) throws FileNotFoundException
    {
        File file = fileForUri(uri);
        int fileMode = ParcelFileDescriptor.parseMode(mode == null ? "r" : mode);
        return ParcelFileDescriptor.open(file, fileMode);
    }

    @Override
    public Cursor query(Uri uri, String[] projection, String selection, String[] selectionArgs, String sortOrder)
    {
        File file;
        try
        {
            file = fileForUri(uri);
        }
        catch (Exception e)
        {
            return null;
        }

        String[] cols = projection != null ? projection : COLUMNS;
        String[] values = new String[cols.length];
        int i = 0;
        for (String col : cols)
        {
            if (OpenableColumns.DISPLAY_NAME.equals(col))
                values[i++] = file.getName();
            else if (OpenableColumns.SIZE.equals(col))
                values[i++] = Long.toString(file.length());
        }

        String[] outCols = new String[i];
        String[] outValues = new String[i];
        System.arraycopy(cols, 0, outCols, 0, i);
        System.arraycopy(values, 0, outValues, 0, i);
        MatrixCursor cursor = new MatrixCursor(outCols, 1);
        cursor.addRow(outValues);
        return cursor;
    }

    @Override
    public String getType(Uri uri)
    {
        File file;
        try
        {
            file = fileForUri(uri);
        }
        catch (Exception e)
        {
            return "application/octet-stream";
        }

        String name = file.getName();
        int dot = name.lastIndexOf('.');
        if (dot >= 0)
        {
            String ext = name.substring(dot + 1).toLowerCase();
            if ("apk".equals(ext))
                return "application/vnd.android.package-archive";
            String mime = MimeTypeMap.getSingleton().getMimeTypeFromExtension(ext);
            if (mime != null)
                return mime;
        }
        return "application/octet-stream";
    }

    @Override
    public Uri insert(Uri uri, ContentValues values)
    {
        throw new UnsupportedOperationException();
    }

    @Override
    public int delete(Uri uri, String selection, String[] selectionArgs)
    {
        throw new UnsupportedOperationException();
    }

    @Override
    public int update(Uri uri, ContentValues values, String selection, String[] selectionArgs)
    {
        throw new UnsupportedOperationException();
    }
}
