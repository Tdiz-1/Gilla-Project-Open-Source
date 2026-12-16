// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed for the restored project from the shipped build's metadata (no method bodies survived).
// Keeps the content key (GillaContent) between runs: a small file in the app's own storage, the key in it
// sealed with an AES key that never leaves the Android key store (AES/GCM), and bound to the exact build
// so a new build asks again.
//
// Restored project: nothing ever gets a content key (there's no auth server, and this project's content
// isn't encrypted), so there is nothing to keep: Read finds no file and Write is never called. It is
// local only either way; off Android (the editor, desktop tests) it keeps nothing.
using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

public static class GillaContentKeyCache
{
    private const string Alias = "gilla_content_key";
    private static readonly byte[] Magic = { (byte)'G', (byte)'C', (byte)'K', (byte)'1' };
    private static int warnings;

    private static string FilePath
    {
        get { return Path.Combine(Application.persistentDataPath, "gilla-content.key"); }
    }

    // The build a kept key belongs to.
    private static byte[] Bound(string build)
    {
        using (SHA256 sha = SHA256.Create()) return sha.ComputeHash(Encoding.UTF8.GetBytes("gilla-content|" + (build ?? "")));
    }

    private static void Warn(string what)
    {
        if (warnings >= 3) return;
        warnings++;
        Debug.LogWarning("[GillaContentKeyCache] " + what);
    }

    public static bool Read(string build, out byte[] key)
    {
        key = null;
        string path = FilePath;
        if (!File.Exists(path)) return false;
        try
        {
            byte[] all = File.ReadAllBytes(path);
            byte[] bound = Bound(build);
            int head = Magic.Length + bound.Length + 12;
            if (all.Length <= head) return false;
            for (int i = 0; i < Magic.Length; i++)
            {
                if (all[i] != Magic[i]) return false;
            }
            for (int i = 0; i < bound.Length; i++)
            {
                if (all[Magic.Length + i] != bound[i]) return false;   // another build's key
            }
            byte[] iv = new byte[12];
            Buffer.BlockCopy(all, Magic.Length + bound.Length, iv, 0, 12);
            byte[] sealedKey = new byte[all.Length - head];
            Buffer.BlockCopy(all, head, sealedKey, 0, sealedKey.Length);
            using (AndroidJavaObject secret = SecretKey(false))
            {
                if (secret == null) return false;
                using (AndroidJavaClass cipherClass = new AndroidJavaClass("javax.crypto.Cipher"))
                using (AndroidJavaObject cipher = cipherClass.CallStatic<AndroidJavaObject>("getInstance", "AES/GCM/NoPadding"))
                using (AndroidJavaObject spec = new AndroidJavaObject("javax.crypto.spec.GCMParameterSpec", 128, ToJava(iv)))
                {
                    cipher.Call("init", 2, secret, spec);   // DECRYPT_MODE
                    cipher.Call("updateAAD", ToJava(bound));
                    key = FromJava(cipher.Call<sbyte[]>("doFinal", ToJava(sealedKey)));
                }
            }
            return key != null && key.Length == 32;
        }
        catch (Exception e)
        {
            Warn("couldn't read the kept key: " + e.GetType().Name);
            key = null;
            return false;
        }
    }

    public static bool Write(string build, byte[] key)
    {
        if (key == null || key.Length != 32) return false;
        try
        {
            byte[] bound = Bound(build);
            byte[] iv;
            byte[] sealedKey;
            using (AndroidJavaObject secret = SecretKey(true))
            {
                if (secret == null) return false;
                using (AndroidJavaClass cipherClass = new AndroidJavaClass("javax.crypto.Cipher"))
                using (AndroidJavaObject cipher = cipherClass.CallStatic<AndroidJavaObject>("getInstance", "AES/GCM/NoPadding"))
                {
                    cipher.Call("init", 1, secret);   // ENCRYPT_MODE (the key store picks the IV)
                    cipher.Call("updateAAD", ToJava(bound));
                    sealedKey = FromJava(cipher.Call<sbyte[]>("doFinal", ToJava(key)));
                    iv = FromJava(cipher.Call<sbyte[]>("getIV"));
                }
            }
            if (sealedKey == null || iv == null || iv.Length != 12) return false;
            using (MemoryStream m = new MemoryStream())
            {
                m.Write(Magic, 0, Magic.Length);
                m.Write(bound, 0, bound.Length);
                m.Write(iv, 0, iv.Length);
                m.Write(sealedKey, 0, sealedKey.Length);
                File.WriteAllBytes(FilePath, m.ToArray());
            }
            return true;
        }
        catch (Exception e)
        {
            Warn("couldn't keep the key: " + e.GetType().Name);
            return false;
        }
    }

    public static void Forget()
    {
        try
        {
            if (File.Exists(FilePath)) File.Delete(FilePath);
        }
        catch (Exception e)
        {
            Warn("couldn't forget the kept key: " + e.GetType().Name);
        }
    }

    // The key store's AES key (made the first time when make is true). Null off Android.
    private static AndroidJavaObject SecretKey(bool make)
    {
        using (AndroidJavaObject store = OpenKeyStore())
        {
            if (store == null) return null;
            if (store.Call<bool>("containsAlias", Alias))
            {
                // getKey(alias, (char[]) null), by its exact signature.
                IntPtr cls = AndroidJNI.GetObjectClass(store.GetRawObject());
                IntPtr getKey = AndroidJNI.GetMethodID(cls, "getKey", "(Ljava/lang/String;[C)Ljava/security/Key;");
                IntPtr alias = AndroidJNI.NewStringUTF(Alias);
                IntPtr found = AndroidJNI.CallObjectMethod(store.GetRawObject(), getKey, new jvalue[] { new jvalue { l = alias }, new jvalue { l = IntPtr.Zero } });
                AndroidJNI.DeleteLocalRef(alias);
                AndroidJNI.DeleteLocalRef(cls);
                if (JavaFailed()) return null;
                if (found == IntPtr.Zero) return null;
                AndroidJavaObject secret = new AndroidJavaObject(found);
                AndroidJNI.DeleteLocalRef(found);
                return secret;
            }
            if (!make) return null;
        }
        using (AndroidJavaClass generatorClass = new AndroidJavaClass("javax.crypto.KeyGenerator"))
        using (AndroidJavaObject generator = generatorClass.CallStatic<AndroidJavaObject>("getInstance", "AES", "AndroidKeyStore"))
        using (AndroidJavaObject builder = new AndroidJavaObject("android.security.keystore.KeyGenParameterSpec$Builder", Alias, 3))   // ENCRYPT | DECRYPT
        {
            builder.Call<AndroidJavaObject>("setBlockModes", (object)new string[] { "GCM" }).Dispose();
            builder.Call<AndroidJavaObject>("setEncryptionPaddings", (object)new string[] { "NoPadding" }).Dispose();
            builder.Call<AndroidJavaObject>("setKeySize", 256).Dispose();
            using (AndroidJavaObject spec = builder.Call<AndroidJavaObject>("build"))
            {
                generator.Call("init", spec);
            }
            return generator.Call<AndroidJavaObject>("generateKey");
        }
    }

    private static AndroidJavaObject OpenKeyStore()
    {
        if (Application.platform != RuntimePlatform.Android) return null;
        AndroidJavaObject store;
        using (AndroidJavaClass storeClass = new AndroidJavaClass("java.security.KeyStore"))
            store = storeClass.CallStatic<AndroidJavaObject>("getInstance", "AndroidKeyStore");
        if (store == null) return null;
        // load((KeyStore.LoadStoreParameter) null), called by its exact signature (a bare null is ambiguous).
        IntPtr cls = AndroidJNI.GetObjectClass(store.GetRawObject());
        IntPtr load = AndroidJNI.GetMethodID(cls, "load", "(Ljava/security/KeyStore$LoadStoreParameter;)V");
        AndroidJNI.CallVoidMethod(store.GetRawObject(), load, new jvalue[] { new jvalue { l = IntPtr.Zero } });
        AndroidJNI.DeleteLocalRef(cls);
        if (JavaFailed())
        {
            store.Dispose();
            return null;
        }
        return store;
    }

    // Clears a pending Java exception (true when there was one).
    private static bool JavaFailed()
    {
        IntPtr thrown = AndroidJNI.ExceptionOccurred();
        if (thrown == IntPtr.Zero) return false;
        AndroidJNI.ExceptionClear();
        AndroidJNI.DeleteLocalRef(thrown);
        return true;
    }

    private static sbyte[] ToJava(byte[] bytes)
    {
        if (bytes == null) return null;
        sbyte[] s = new sbyte[bytes.Length];
        Buffer.BlockCopy(bytes, 0, s, 0, bytes.Length);
        return s;
    }

    private static byte[] FromJava(sbyte[] bytes)
    {
        if (bytes == null) return null;
        byte[] b = new byte[bytes.Length];
        Buffer.BlockCopy(bytes, 0, b, 0, bytes.Length);
        return b;
    }
}
