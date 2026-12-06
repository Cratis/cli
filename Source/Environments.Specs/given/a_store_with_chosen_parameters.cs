// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Cryptography;
using System.Text;

namespace Cratis.Environments.given;

public class a_store_with_chosen_parameters : a_temp_project
{
    protected static readonly string ValidSalt = Convert.ToBase64String(new byte[32]);

    protected void WriteStore(string name, string passphrase, int iterations, string algorithm = KdfParameters.Pbkdf2Sha256, string? salt = null)
    {
        salt ??= ValidSalt;
        var saltBytes = Convert.TryFromBase64String(salt, new byte[64], out _) ? Convert.FromBase64String(salt) : new byte[32];
        var key = Rfc2898DeriveBytes.Pbkdf2(Encoding.UTF8.GetBytes(passphrase), saltBytes, iterations is >= KdfParameters.LegacyMinimumIterations and <= 600_000 ? iterations : 1000, HashAlgorithmName.SHA256, 32);
        var document = new EnvironmentDocument
        {
            SecretsProvider = EnvironmentDocument.PassphraseProvider,
            Kdf = new KdfParameters(algorithm, iterations),
            EncryptionSalt = salt,
            EncryptionCheck = Encrypt(key, "cratis-environment-passphrase-check", "\0check")
        };
        document.Config["plain"] = ConfigEntry.Plain("visible");
        _environments.Save(name, document);
    }

    protected void AddSecret(string name, string passphrase, string key, string value)
    {
        var document = _environments.Load(name);
        var derived = Rfc2898DeriveBytes.Pbkdf2(Encoding.UTF8.GetBytes(passphrase), new byte[32], document.Kdf!.Iterations, HashAlgorithmName.SHA256, 32);
        document.Config[key] = new ConfigEntry(ConfigEntryKind.Secure, Encrypt(derived, value, key));
        _environments.Save(name, document);
    }

    static string Encrypt(byte[] key, string plaintext, string context)
    {
        var nonce = RandomNumberGenerator.GetBytes(12);
        var data = Encoding.UTF8.GetBytes(plaintext);
        var cipher = new byte[data.Length];
        var tag = new byte[16];
        using var aes = new AesGcm(key, 16);
        aes.Encrypt(nonce, data, cipher, tag, Encoding.UTF8.GetBytes(context));
        return Convert.ToBase64String([.. nonce, .. tag, .. cipher]);
    }
}
