using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace DashboardApi.Features.Push;

/// <summary>
/// Web Push ohne Fremdpaket: Nachrichtenverschlüsselung mit aes128gcm (RFC 8291/8188) und VAPID-Kopf (RFC 8292).
/// Apple verlangt genau diese Verfahren; die Bibliothek WebPush spricht nur das ältere aesgcm mit dem Schema „WebPush“.
/// Gegen die Testwerte aus Appendix A von RFC 8291 geprüft; dieselbe Datei liegt in website-api und dashboard-api.
/// </summary>
public static class WebPushProtocol
{
	private const int RecordSize = 4096;
	private static readonly TimeSpan VapidLifetime = TimeSpan.FromHours(12); // ein Token darf höchstens 24 Stunden gelten

	/// <summary>Kopf (21 Byte + Schlüssel-Id 65 Byte), Padding-Byte und GCM-Tag gehen von den 4096 Byte ab.</summary>
	public const int MaxPlaintextLength = RecordSize - 86 - 16 - 1;

	/// <summary>Verschlüsselt für ein Abo; das Ergebnis ist der fertige HTTP-Body (ein einziger Record).</summary>
	public static byte[] Encrypt(byte[] plaintext, string p256dh, string auth, ECParameters? ephemeral = null, byte[]? salt = null)
	{
		if (plaintext.Length > MaxPlaintextLength) throw new ArgumentException("Push message is too long.", nameof(plaintext));

		byte[] uaPublic = FromBase64Url(p256dh);
		byte[] authSecret = FromBase64Url(auth);
		using ECDiffieHellman asKey = ephemeral is { } given ? ECDiffieHellman.Create(given) : ECDiffieHellman.Create(ECCurve.NamedCurves.nistP256);
		byte[] asPublic = PublicPoint(asKey.ExportParameters(false));
		using ECDiffieHellman uaKey = ECDiffieHellman.Create(new ECParameters
		{
			Curve = ECCurve.NamedCurves.nistP256,
			Q = new ECPoint { X = uaPublic[1..33], Y = uaPublic[33..65] },
		});
		byte[] ecdhSecret = asKey.DeriveRawSecretAgreement(uaKey.PublicKey);

		byte[] keyInfo = [.. "WebPush: info\0"u8, .. uaPublic, .. asPublic];
		byte[] ikm = HKDF.Expand(HashAlgorithmName.SHA256, HKDF.Extract(HashAlgorithmName.SHA256, ecdhSecret, authSecret), 32, keyInfo);
		salt ??= RandomNumberGenerator.GetBytes(16);
		byte[] prk = HKDF.Extract(HashAlgorithmName.SHA256, ikm, salt);
		byte[] cek = HKDF.Expand(HashAlgorithmName.SHA256, prk, 16, "Content-Encoding: aes128gcm\0"u8.ToArray());
		byte[] nonce = HKDF.Expand(HashAlgorithmName.SHA256, prk, 12, "Content-Encoding: nonce\0"u8.ToArray());

		byte[] padded = [.. plaintext, 2]; // 0x02 markiert den letzten (hier einzigen) Record
		byte[] ciphertext = new byte[padded.Length];
		byte[] tag = new byte[16];
		using AesGcm aes = new(cek, tag.Length);
		aes.Encrypt(nonce, padded, ciphertext, tag);

		byte[] header = new byte[21];
		salt.CopyTo(header, 0);
		BinaryPrimitives.WriteUInt32BigEndian(header.AsSpan(16), RecordSize);
		header[20] = (byte)asPublic.Length;
		return [.. header, .. asPublic, .. ciphertext, .. tag];
	}

	/// <summary>Wert für den Authorization-Header: signiertes Token für den Push-Dienst plus öffentlicher Schlüssel.</summary>
	public static string VapidHeader(string audience, string publicKey, string privateKey, string subject, DateTimeOffset now)
	{
		string header = Base64Url(JsonSerializer.SerializeToUtf8Bytes(new { typ = "JWT", alg = "ES256" }));
		string claims = Base64Url(JsonSerializer.SerializeToUtf8Bytes(new { aud = audience, exp = (now + VapidLifetime).ToUnixTimeSeconds(), sub = subject }));

		byte[] point = FromBase64Url(publicKey);
		using ECDsa signer = ECDsa.Create(new ECParameters
		{
			Curve = ECCurve.NamedCurves.nistP256,
			D = FromBase64Url(privateKey),
			Q = new ECPoint { X = point[1..33], Y = point[33..65] },
		});
		// ES256 braucht die rohe Signatur (R und S je 32 Byte), nicht DER.
		byte[] signature = signer.SignData(Encoding.ASCII.GetBytes($"{header}.{claims}"), HashAlgorithmName.SHA256, DSASignatureFormat.IeeeP1363FixedFieldConcatenation);
		return $"vapid t={header}.{claims}.{Base64Url(signature)}, k={publicKey}";
	}

	/// <summary>Baut die POST-Anfrage an den Push-Dienst des Geräts.</summary>
	public static HttpRequestMessage CreateRequest(string endpoint, string p256dh, string auth, byte[] plaintext, string vapidPublicKey, string vapidPrivateKey, string vapidSubject, DateTimeOffset now)
	{
		string audience = new Uri(endpoint).GetLeftPart(UriPartial.Authority);
		HttpRequestMessage request = new(HttpMethod.Post, endpoint) { Content = new ByteArrayContent(Encrypt(plaintext, p256dh, auth)) };
		request.Content.Headers.ContentType = new("application/octet-stream");
		request.Content.Headers.ContentEncoding.Add("aes128gcm");
		request.Headers.TryAddWithoutValidation("Authorization", VapidHeader(audience, vapidPublicKey, vapidPrivateKey, vapidSubject, now));
		request.Headers.Add("TTL", "86400"); // eine Kontaktanfrage ist auch nach einem Tag noch eine Mitteilung wert
		request.Headers.Add("Urgency", "normal");
		return request;
	}

	public static byte[] FromBase64Url(string value)
		=> Convert.FromBase64String(value.Replace('-', '+').Replace('_', '/').PadRight((value.Length + 3) / 4 * 4, '='));

	public static string Base64Url(byte[] bytes) => Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');

	private static byte[] PublicPoint(ECParameters parameters) => [4, .. parameters.Q.X!, .. parameters.Q.Y!];
}
