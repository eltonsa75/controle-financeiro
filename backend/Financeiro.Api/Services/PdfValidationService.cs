using Microsoft.AspNetCore.Http;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace FinanceiroApi.Services;

public class PdfValidationService
{
    public const long MaxFileSize = 19L * 1024 * 1024;

    public async Task<(bool Valido, string Mensagem, int StatusCode)>
        ValidarAsync(
            IFormFile? arquivo,
            CancellationToken cancellationToken = default)
    {
        // 1. Valida se o arquivo foi recebido.
        if (arquivo == null || arquivo.Length == 0)
        {
            return (
                false,
                "Nenhum arquivo PDF foi recebido.",
                StatusCodes.Status400BadRequest
            );
        }

        // 2. Valida o tamanho máximo.
        if (arquivo.Length > MaxFileSize)
        {
            return (
                false,
                "O arquivo excede o limite de 19 MB.",
                StatusCodes.Status413PayloadTooLarge
            );
        }

        // 3. Valida a extensão.
        var extensao = Path.GetExtension(arquivo.FileName);

        if (!string.Equals(
                extensao,
                ".pdf",
                StringComparison.OrdinalIgnoreCase))
        {
            return (
                false,
                "Somente arquivos PDF são permitidos.",
                StatusCodes.Status400BadRequest
            );
        }

        // 4. Valida o Content-Type informado.
        var contentType = arquivo.ContentType?
            .Split(';')[0]
            .Trim();

        if (!string.Equals(
                contentType,
                "application/pdf",
                StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(
                contentType,
                "application/octet-stream",
                StringComparison.OrdinalIgnoreCase))
        {
            return (
                false,
                "O tipo do arquivo não é permitido.",
                StatusCodes.Status400BadRequest
            );
        }

        // 5. Valida a assinatura binária do PDF.
        await using var stream = arquivo.OpenReadStream();

        var assinatura = new byte[5];

        int totalLido = 0;

        while (totalLido < assinatura.Length)
        {
            int bytesLidos = await stream.ReadAsync(
                assinatura.AsMemory(
                    totalLido,
                    assinatura.Length - totalLido),
                cancellationToken
            );

            if (bytesLidos == 0)
                break;

            totalLido += bytesLidos;
        }

        bool assinaturaValida =
            totalLido == 5 &&
            assinatura[0] == 0x25 && // %
            assinatura[1] == 0x50 && // P
            assinatura[2] == 0x44 && // D
            assinatura[3] == 0x46 && // F
            assinatura[4] == 0x2D;   // -

        if (!assinaturaValida)
        {
            return (
                false,
                "O arquivo não possui uma assinatura PDF válida.",
                StatusCodes.Status400BadRequest
            );
        }

        return (
            true,
            "Arquivo aprovado na validação inicial.",
            StatusCodes.Status200OK
        );
    }
}