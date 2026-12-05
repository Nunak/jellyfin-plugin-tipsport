using System.Globalization;
using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Jellyfin.Plugin.Tipsport;

/// <summary>Provider information is an access decision, never a playable media address.</summary>
internal static class ProviderStreamReply
{
    internal static (string Type, Uri Target) Read(JsonElement root)
    {
        var type = Catalogue.Text(root, "type");
        if (type == "INF") throw Information(Catalogue.Text(root, "data"));
        if (type.Contains("URL", StringComparison.Ordinal) && type is not ("URL_IMG" or "URL_TVCOM"))
            throw new TipsportException("Tento typ přenosu plugin nepodporuje.");
        return (type, TipsportClient.CheckedUri(Catalogue.Text(root, "data")));
    }

    private static TipsportException Information(string data)
    {
        // Only recognize a bounded, known provider message. Do not publish arbitrary HTML,
        // account information, or signed addresses from an upstream response to viewers.
        var text = WebUtility.HtmlDecode(Regex.Replace(data[..Math.Min(data.Length, 4096)], "<[^>]*>", " ", RegexOptions.NonBacktracking))
            .Replace('\u00a0', ' ');
        var activity = Regex.Match(text, @"vsazeno\s+alespoň\s+(?<amount>[0-9]{1,6})\s*Kč\s+za\s+posledních\s+(?<days>[0-9]{1,3})\s+dní", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.NonBacktracking);
        if (activity.Success && int.Parse(activity.Groups["amount"].Value, CultureInfo.InvariantCulture) > 0 && int.Parse(activity.Groups["days"].Value, CultureInfo.InvariantCulture) > 0)
        {
            var amount = activity.Groups["amount"].Value;
            var days = activity.Groups["days"].Value;
            return new TipsportException("Tipsport nepovolil přehrávání: účet nesplňuje podmínku aktivity (" + amount + " Kč za posledních " + days + " dní). Podrobnosti jsou na webu Tipsportu.",
                viewerNotice: "Tipsport · podmínka sledování: " + amount + " Kč / " + days + " dní");
        }
        return new TipsportException("Tipsport tento přenos nyní neposkytuje. Podrobnosti ověřte přímo na webu Tipsportu; samotné obnovení přihlášení nemusí dostupnost změnit.",
            viewerNotice: "Tipsport · poskytovatel nyní nepovolil tento přenos");
    }
}
