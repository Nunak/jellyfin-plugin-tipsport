using System.Text.Json;
using Jellyfin.Plugin.Tipsport;
using Xunit;

namespace Tipsport.Tests;

public sealed class ProviderStreamReplyTests
{
    [Fact]
    public void OnAirInformationExplainsAccountRequirementWithoutRequestingAnotherLogin()
    {
        using var json = JsonDocument.Parse("""{"type":"INF","status":"ONAIR","data":"Stream teď není možné spustit. Ke sledování streamu stačí mít vsazeno alespoň 30 Kč za posledních 29 dní."}""");
        var error = Assert.Throws<TipsportException>(() => ProviderStreamReply.Read(json.RootElement));
        Assert.False(error.AuthenticationRequired);
        Assert.Contains("30 Kč za posledních 29 dní", error.Message);
        Assert.Contains("30 Kč / 29 dní", error.ViewerNotice);
        Assert.DoesNotContain("adresa", error.Message);
    }

    [Fact]
    public void KnownMessageCanContainMarkupButOnlyBoundedNumbersArePublished()
    {
        using var json = JsonDocument.Parse("""{"type":"INF","data":"<div>vsazeno alespoň <b>50</b>&nbsp;Kč za posledních 7 dní.</div><script>private-secret</script> https://cdn.example/?token=private-secret"}""");
        var error = Assert.Throws<TipsportException>(() => ProviderStreamReply.Read(json.RootElement));
        Assert.Contains("50 Kč za posledních 7 dní", error.Message);
        Assert.DoesNotContain("private-secret", error.Message + error.ViewerNotice);
        Assert.DoesNotContain("<", error.Message + error.ViewerNotice);
    }

    [Theory]
    [InlineData("https://cdn.example/private-token.m3u8")]
    [InlineData("<script>private-secret</script> account: private-secret")]
    [InlineData("vsazeno alespoň 0 Kč za posledních 0 dní")]
    [InlineData("")]
    public void OtherInformationNeverBecomesMediaOrLeaksProviderContents(string data)
    {
        using var json = JsonDocument.Parse(JsonSerializer.Serialize(new { type = "INF", data }));
        var error = Assert.Throws<TipsportException>(() => ProviderStreamReply.Read(json.RootElement));
        Assert.False(error.AuthenticationRequired);
        Assert.Contains("Tipsport tento přenos nyní neposkytuje", error.Message);
        Assert.DoesNotContain("private", error.Message + error.ViewerNotice);
    }

    [Theory]
    [InlineData("HLS")]
    [InlineData("URL_IMG")]
    [InlineData("URL_TVCOM")]
    public void SupportedTargetsKeepTheirProviderTypeAndValidatedAddress(string type)
    {
        using var json = JsonDocument.Parse(JsonSerializer.Serialize(new { type, data = "https://cdn.example/live.m3u8?signature=private" }));
        var target = ProviderStreamReply.Read(json.RootElement);
        Assert.Equal(type, target.Type);
        Assert.Equal("https://cdn.example/live.m3u8?signature=private", target.Target.AbsoluteUri);
    }

    [Theory]
    [InlineData("http://cdn.example/live.m3u8")]
    [InlineData("https://127.0.0.1/live.m3u8")]
    [InlineData("https://user:password@cdn.example/live.m3u8")]
    [InlineData("javascript:private-secret")]
    [InlineData("not-a-url-private-secret")]
    public void PlaybackStillRejectsUnsafeTargetsWithoutLeakingThem(string data)
    {
        using var json = JsonDocument.Parse(JsonSerializer.Serialize(new { type = "HLS", data }));
        var error = Assert.Throws<TipsportException>(() => ProviderStreamReply.Read(json.RootElement));
        Assert.Null(error.ViewerNotice);
        Assert.DoesNotContain(data, error.Message);
    }

    [Fact]
    public void UnknownUrlProvidersAreRejectedBeforeTheirDataIsTreatedAsAnAddress()
    {
        using var json = JsonDocument.Parse("""{"type":"URL_NEW_PROVIDER","data":"private-secret"}""");
        var error = Assert.Throws<TipsportException>(() => ProviderStreamReply.Read(json.RootElement));
        Assert.Contains("typ přenosu", error.Message);
        Assert.DoesNotContain("private-secret", error.Message);
    }
}
