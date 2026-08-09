using System.Security.Cryptography;
using System.Text;

namespace Sentinela.Server;

internal sealed class DownloadAccessService
{
    public DownloadAccessService(IConfiguration configuration)
    {
        AccessCode = configuration["SENTINELA_DOWNLOAD_CODE"]
            ?? Convert.ToHexString(RandomNumberGenerator.GetBytes(4));

        if (AccessCode.Length < 8)
        {
            throw new InvalidOperationException(
                "O código temporário de download deve possuir pelo menos 8 caracteres.");
        }
    }

    public string AccessCode { get; }

    public bool IsValid(string candidate)
    {
        var expectedBytes = Encoding.UTF8.GetBytes(AccessCode);
        var candidateBytes = Encoding.UTF8.GetBytes(candidate);

        return expectedBytes.Length == candidateBytes.Length &&
            CryptographicOperations.FixedTimeEquals(expectedBytes, candidateBytes);
    }
}
