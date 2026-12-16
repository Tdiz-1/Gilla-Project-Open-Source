// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Shipped-build additions to GillaPurchases: Meta-store purchases still on their way.
// When Meta's checkout says something was bought (or its answer never came, and Meta's list of
// what you've bought has it), the server is asked to put it on your account; until it shows up
// there, the purchase is "awaited": remembered on the device, the server asked again after longer
// and longer waits, and Meta asked now and then whether it's still bought (a refund drops it).
// Stands show such a purchase as CHECKING (Arriving).
// Only the Meta store's flow: with the PlayFab economy (GillaEconomy.Active) or without Meta's
// platform, nothing is ever awaited and none of this runs.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;
using Oculus.Platform;
using Oculus.Platform.Models;

public static partial class GillaPurchases
{
    // SKUs no longer sold (no prices asked for), still put on the account if they were bought.
    private static readonly string[] RetiredSkus = new string[0];
    // Seconds before the server is asked again about an awaited purchase (the last one repeats).
    private static readonly float[] AskAfter = new float[] { 5f, 15f, 30f, 60f, 120f, 300f };
    private const string AwaitKey = "Gilla.Purchases.Awaiting";
    private const long AwaitAtMost = 7L * 24 * 3600 * 1000;      // a week, then it's given up on

    // sku -> when it was first awaited (ms since 1970).
    private static readonly Dictionary<string, long> awaiting = new Dictionary<string, long>();
    private static bool awaitLoaded;
    private static int asks;
    private static float nextAwaitAsk;
    private static GameObject asker;

    private sealed class Asker : MonoBehaviour
    {
        private void Update()
        {
            AskAgain();
        }
    }

    // Whether a purchase is bought but not on the account yet.
    public static bool Arriving(string sku)
    {
        if (string.IsNullOrEmpty(sku) || GillaEconomy.Active)
        {
            return false;
        }
        LoadAwaiting();
        return awaiting.ContainsKey(sku);
    }

    // Asks Meta whether this was bought after all; if so, waits for it.
    private static void AwaitIfMetaSays(string sku)
    {
        if (string.IsNullOrEmpty(sku) || GillaEconomy.Active || UnityEngine.Application.isEditor || !Core.IsInitialized())
        {
            return;
        }
        IAP.GetViewerPurchases().OnComplete(message =>
        {
            if (message.IsError || message.Data == null)
            {
                return;
            }
            foreach (Purchase purchase in message.Data)
            {
                if (purchase != null && purchase.Sku == sku)
                {
                    if (!Have(sku))
                    {
                        Debug.Log("[GillaPurchases] Meta says " + sku + " was bought: waiting for it to reach the account");
                        Await(sku);
                    }
                    return;
                }
            }
        });
    }

    private static void Await(string sku)
    {
        if (string.IsNullOrEmpty(sku) || GillaEconomy.Active)
        {
            return;
        }
        LoadAwaiting();
        if (Have(sku))
        {
            return;
        }
        if (!awaiting.ContainsKey(sku))
        {
            awaiting[sku] = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            SaveAwaiting();
        }
        StartAsking();
    }

    private static void StopAwaiting(string sku, string why)
    {
        if (awaiting.Remove(sku))
        {
            SaveAwaiting();
            Debug.Log("[GillaPurchases] no longer waiting for " + sku + ": " + why);
        }
    }

    // Meta's list of what's bought: what isn't on it any more (refunded) isn't waited for.
    private static void DropUnbought(HashSet<string> bought)
    {
        if (bought == null || awaiting.Count == 0)
        {
            return;
        }
        List<string> skus = new List<string>(awaiting.Keys);
        for (int i = 0; i < skus.Count; i++)
        {
            if (!bought.Contains(skus[i]))
            {
                StopAwaiting(skus[i], "Meta says it isn't bought");
            }
        }
    }

    private static void Recheck()
    {
        if (GillaEconomy.Active || !Core.IsInitialized())
        {
            return;
        }
        IAP.GetViewerPurchases().OnComplete(message =>
        {
            if (message.IsError || message.Data == null || message.Data.HasNextPage)
            {
                return;      // not sure of the whole list: keep waiting
            }
            HashSet<string> bought = new HashSet<string>();
            foreach (Purchase purchase in message.Data)
            {
                if (purchase != null) bought.Add(purchase.Sku);
            }
            DropUnbought(bought);
        });
    }

    // Meta's prices, a page at a time.
    private static void TookPrices(string[] skus, Message<ProductList> message)
    {
        asking--;
        if (message.IsError)
        {
            if (skus.Length < 2)
            {
                return;
            }
            oneByOne = true;
            Debug.unityLogger.Log(LogType.Warning, "[GillaPurchases] couldn't read the prices all at once, asking for each: " + message.GetError().Message);
            return;
        }
        ProductList list = message.Data;
        if (list == null)
        {
            return;
        }
        foreach (Product product in list)
        {
            if (product != null && !string.IsNullOrEmpty(product.Sku))
            {
                prices[product.Sku] = product.FormattedPrice;
            }
        }
        if (list.HasNextPage)
        {
            asking++;
            IAP.GetNextProductListPage(list).OnComplete(next => TookPrices(skus, next));
        }
    }

    private static void LoadAwaiting()
    {
        if (awaitLoaded)
        {
            return;
        }
        awaitLoaded = true;
        awaiting.Clear();
        string saved = PlayerPrefs.GetString(AwaitKey, "");
        if (string.IsNullOrEmpty(saved))
        {
            return;
        }
        string[] parts = saved.Split(',');
        for (int i = 0; i < parts.Length; i++)
        {
            string part = parts[i];
            int eq = part.IndexOf('=');
            string sku = eq > 0 ? part.Substring(0, eq) : part;
            long at = 0;
            if (eq > 0) long.TryParse(part.Substring(eq + 1), NumberStyles.Integer, CultureInfo.InvariantCulture, out at);
            if (sku.Length > 0) awaiting[sku] = at;
        }
    }

    private static void SaveAwaiting()
    {
        StringBuilder sb = new StringBuilder();
        foreach (KeyValuePair<string, long> e in awaiting)
        {
            if (sb.Length > 0) sb.Append(',');
            sb.Append(e.Key).Append('=').Append(e.Value.ToString(CultureInfo.InvariantCulture));
        }
        if (sb.Length == 0) PlayerPrefs.DeleteKey(AwaitKey);
        else PlayerPrefs.SetString(AwaitKey, sb.ToString());
        PlayerPrefs.Save();
    }

    // Each frame while something's awaited (Asker).
    private static void AskAgain()
    {
        if (GillaEconomy.Active || awaiting.Count == 0)
        {
            StopAsking();
            return;
        }
        long nowMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        List<string> skus = new List<string>(awaiting.Keys);
        for (int i = 0; i < skus.Count; i++)
        {
            string sku = skus[i];
            if (Have(sku))
            {
                StopAwaiting(sku, "it's on the account");
            }
            else if (awaiting[sku] > 0 && nowMs - awaiting[sku] > AwaitAtMost)
            {
                StopAwaiting(sku, "the server never put it on the account");
            }
        }
        if (awaiting.Count == 0)
        {
            StopAsking();
            return;
        }
        float now = Time.unscaledTime;
        if (now < nextAwaitAsk)
        {
            return;
        }
        if (!GillaCloud.SignedIn)
        {
            nextAwaitAsk = now + 5f;
            return;
        }
        foreach (string sku in awaiting.Keys)
        {
            GillaCloud.RedeemPurchases(sku);
        }
        asks++;
        if (asks == 2 || asks % 6 == 0)
        {
            Recheck();
        }
        nextAwaitAsk = now + AskAfter[Mathf.Min(asks, AskAfter.Length - 1)];
    }

    private static void StartAsking()
    {
        if (GillaEconomy.Active || !UnityEngine.Application.isPlaying)
        {
            return;
        }
        asks = 0;
        nextAwaitAsk = Time.unscaledTime + AskAfter[0];
        if (asker != null)
        {
            return;
        }
        asker = new GameObject("GillaPurchases");
        asker.hideFlags = HideFlags.HideInHierarchy;
        UnityEngine.Object.DontDestroyOnLoad(asker);
        asker.AddComponent<Asker>();
    }

    private static void StopAsking()
    {
        if (asker != null)
        {
            UnityEngine.Object.Destroy(asker);
            asker = null;
        }
    }
}
