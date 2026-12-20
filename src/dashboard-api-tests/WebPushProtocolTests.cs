using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using DashboardApi.Features.Push;

namespace DashboardApi.Tests;

public sealed class WebPushProtocolTests
{
	// Testwerte aus Appendix A von RFC 8291.
	private const string Plaintext = "When I grow up, I want to be a watermelon";
	private const string AsPrivate = "yfWPiYE-n46HLnH0KqZOF1fJJU3MYrct3AELtAQ-oRw";
	private const string AsPublic = "BP4z9KsN6nGRTbVYI_c7VJSPQTBtkgcy27mlmlMoZIIgDll6e3vCYLocInmYWAmS6TlzAC8wEqKK6PBru3jl7A8";
	private const string UaPublic = "BCVxsr7N_eNgVRqvHtD0zTZsEc6-VV-JvLexhqUzORcxaOzi6-AYWXvTBHm4bjyPjs7Vd8pZGH6SRpkNtoIAiw4";
	private const string AuthSecret = "BTBZMqHH6r4Tts7J_aSIgg";
	private const string Salt = "DGv6ra1nlYgDCS1FRnbzlw";
	private const string Body = "DGv6ra1nlYgDCS1FRnbzlwAAEABBBP4z9KsN6nGRTbVYI_c7VJSPQTBtkgcy27mlmlMoZIIgDll6e3vCYLocInmYWAmS6TlzAC8wEqKK6PBru3jl7A_yl95bQpu6cVPTpK4Mqgkf1CXztLVBSt2Ks3oZwbuwXPXLWyouBWLVWGNWQexSgSxsj_Qulcy4a-fN";

	private static ECParameters RfcEphemeral()
	{
		byte[] point = WebPushProtocol.FromBase64Url(AsPublic);
		return new ECParameters
		{
			Curve = ECCurve.NamedCurves.nistP256,
			D = WebPushProtocol.FromBase64Url(AsPrivate),
			Q = new ECPoint { X = point[1..33], Y = point[33..65] },
		};
	}

	/// <summary>Wie infrastructure/scripts/generate-vapid-keys.sh: öffentlicher Schlüssel = 0x04 + X + Y, privater = D, beide base64url.</summary>
	private static (string Public, string Private) NewVapidKeys()
	{
		ECParameters p = ECDsa.Create(ECCurve.NamedCurves.nistP256).ExportParameters(true);
		return (WebPushProtocol.Base64Url([4, .. p.Q.X!, .. p.Q.Y!]), WebPushProtocol.Base64Url(p.D!));
	}

	[Fact]
	public void Encryption_matches_the_test_vector_of_RFC_8291()
	{
		byte[] body = WebPushProtocol.Encrypt(Encoding.UTF8.GetBytes(Plaintext), UaPublic, AuthSecret, RfcEphemeral(), WebPushProtocol.FromBase64Url(Salt));

		Assert.Equal(Body, WebPushProtocol.Base64Url(body));
	}

	[Fact]
	public void A_message_that_does_not_fit_into_one_record_is_refused()
	{
		byte[] tooLong = new byte[WebPushProtocol.MaxPlaintextLength + 1];

		Assert.Throws<ArgumentException>(() => WebPushProtocol.Encrypt(tooLong, UaPublic, AuthSecret));
		Assert.NotEmpty(WebPushProtocol.Encrypt(new byte[WebPushProtocol.MaxPlaintextLength], UaPublic, AuthSecret));
	}

	[Fact]
	public void Every_message_gets_its_own_salt_and_server_key()
	{
		byte[] first = WebPushProtocol.Encrypt([1], UaPublic, AuthSecret);
		byte[] second = WebPushProtocol.Encrypt([1], UaPublic, AuthSecret);

		Assert.NotEqual(first[..16], second[..16]);
		Assert.NotEqual(first[21..86], second[21..86]);
	}

	[Fact]
	public void The_vapid_header_carries_a_token_that_the_public_key_verifies()
	{
		var (publicKey, privateKey) = NewVapidKeys();
		DateTimeOffset now = new(2026, 12, 20, 12, 0, 0, TimeSpan.Zero);

		string header = WebPushProtocol.VapidHeader("https://web.push.apple.com", publicKey, privateKey, "mailto:hof@alpakasoelde.at", now);

		Assert.StartsWith("vapid t=", header);
		Assert.EndsWith($", k={publicKey}", header);
		string[] jwt = header["vapid t=".Length..header.IndexOf(", k=", StringComparison.Ordinal)].Split('.');
		using JsonDocument claims = JsonDocument.Parse(WebPushProtocol.FromBase64Url(jwt[1]));
		Assert.Equal("https://web.push.apple.com", claims.RootElement.GetProperty("aud").GetString());
		Assert.Equal("mailto:hof@alpakasoelde.at", claims.RootElement.GetProperty("sub").GetString());
		Assert.Equal(now.AddHours(12).ToUnixTimeSeconds(), claims.RootElement.GetProperty("exp").GetInt64());
		Assert.Equal("ES256", JsonDocument.Parse(WebPushProtocol.FromBase64Url(jwt[0])).RootElement.GetProperty("alg").GetString());

		byte[] point = WebPushProtocol.FromBase64Url(publicKey);
		using ECDsa verifier = ECDsa.Create(new ECParameters { Curve = ECCurve.NamedCurves.nistP256, Q = new ECPoint { X = point[1..33], Y = point[33..65] } });
		Assert.True(verifier.VerifyData(Encoding.ASCII.GetBytes($"{jwt[0]}.{jwt[1]}"), WebPushProtocol.FromBase64Url(jwt[2]), HashAlgorithmName.SHA256, DSASignatureFormat.IeeeP1363FixedFieldConcatenation));
	}

	[Fact]
	public async Task The_request_uses_aes128gcm_the_vapid_scheme_and_the_origin_of_the_endpoint_as_audience()
	{
		var (publicKey, privateKey) = NewVapidKeys();

		using HttpRequestMessage request = WebPushProtocol.CreateRequest("https://web.push.apple.com/QKbq0hO3pQnxNIwsC4BR", UaPublic, AuthSecret, [1, 2, 3], publicKey, privateKey, "mailto:hof@alpakasoelde.at", DateTimeOffset.UtcNow);

		Assert.Equal(HttpMethod.Post, request.Method);
		Assert.Contains("aes128gcm", request.Content!.Headers.ContentEncoding);
		Assert.Equal("application/octet-stream", request.Content.Headers.ContentType!.MediaType);
		Assert.Equal("86400", Assert.Single(request.Headers.GetValues("TTL")));
		string authorization = Assert.Single(request.Headers.GetValues("Authorization"));
		Assert.StartsWith("vapid t=", authorization);
		using JsonDocument claims = JsonDocument.Parse(WebPushProtocol.FromBase64Url(authorization["vapid t=".Length..].Split('.')[1]));
		Assert.Equal("https://web.push.apple.com", claims.RootElement.GetProperty("aud").GetString());
		Assert.Equal(21 + 65 + 3 + 1 + 16, (await request.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken)).Length);
	}
}
