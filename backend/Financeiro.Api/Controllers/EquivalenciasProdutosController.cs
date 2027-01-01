using System;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

using Financeiro.Api.Models.DTO;
using FinanceiroApi.Data;
using FinanceiroApi.Services;

namespace Financeiro.Api.Controllers
{
    // ========================================================
    // CI-024.07.02.04 - API publica de equivalencias
    // ========================================================

    [ApiController]
    [Authorize]
    [Route("api/equivalencias-produtos")]
    [ResponseCache(
        NoStore = true,
        Location = ResponseCacheLocation.None
    )]
    public class EquivalenciasProdutosController
        : ControllerBase
    {
        private readonly AppDbContext _context;

        private readonly PersistenciaEquivalenciaService
            _persistencia;

        private const int LimiteRegistros = 5000;

        public EquivalenciasProdutosController(
            AppDbContext context,
            PersistenciaEquivalenciaService persistencia
        )
        {
            _context = context;
            _persistencia = persistencia;
        }

        // ====================================================
        // 1. Consultar equivalencias do usuario
        // ====================================================

        [HttpGet]
        public async Task<IActionResult> Consultar(
            [FromQuery] string? status = null,
            [FromQuery] int pagina = 1,
            [FromQuery] int tamanhoPagina = 50,
            CancellationToken cancellationToken = default
        )
        {
            cancellationToken.ThrowIfCancellationRequested();

            string? usuarioId = ObterUsuario();

            if (usuarioId is null)
            {
                return UsuarioNaoAutenticado();
            }

            if (pagina < 1 ||
                pagina > LimiteRegistros ||
                tamanhoPagina < 1 ||
                tamanhoPagina > 100)
            {
                return BadRequest(new
                {
                    status = "invalido",
                    motivo = "paginacao_invalida"
                });
            }

            if (status is not null &&
                !StatusValido(status))
            {
                return BadRequest(new
                {
                    status = "invalido",
                    motivo = "status_invalido"
                });
            }

            var consulta = _context.EquivalenciasProdutos
                .AsNoTracking()
                .Where(e => e.UsuarioId == usuarioId);

            if (status is not null)
            {
                consulta = consulta.Where(
                    e => e.Status == status
                );
            }

            var dados = await consulta

                .OrderByDescending(e => e.AtualizadoEmUtc)

                .ThenByDescending(e => e.Id)

                .Take(LimiteRegistros + 1)

                .ToListAsync(cancellationToken);

            if (dados.Count > LimiteRegistros)
            {
                return UnprocessableEntity(new
                {
                    status = "limite_excedido",
                    motivo = "refinar_filtros_consulta"
                });
            }

            // Revalida a identidade de forma ordinal.
            // Nao depende somente da collation do banco.

            var registros = dados

                .Where(e => string.Equals(
                    e.UsuarioId,
                    usuarioId,
                    StringComparison.Ordinal
                ))

                .Where(e =>
                    status is null ||
                    string.Equals(
                        e.Status,
                        status,
                        StringComparison.Ordinal
                    )
                )

                .ToList();

            int totalRegistros = registros.Count;

            int totalPaginas = (int)Math.Ceiling(
                (double)totalRegistros / tamanhoPagina
            );

            var equivalencias = registros

                .Skip((pagina - 1) * tamanhoPagina)

                .Take(tamanhoPagina)

                .Select(e =>
                    new EquivalenciaProdutoPublicaDto(

                        Id: e.Id.ToString(
                            CultureInfo.InvariantCulture
                        ),

                        ItemIdA: e.ItemLancamentoIdA,

                        IdentificadorA: e.IdentificadorA,

                        DescricaoA: e.DescricaoA,

                        ItemIdB: e.ItemLancamentoIdB,

                        IdentificadorB: e.IdentificadorB,

                        DescricaoB: e.DescricaoB,

                        Status: e.Status,

                        Versao: e.Versao.ToString(
                            CultureInfo.InvariantCulture
                        ),

                        CriadoEmUtc: DateTime.SpecifyKind(
                            e.CriadoEmUtc,
                            DateTimeKind.Utc
                        ),

                        AtualizadoEmUtc: DateTime.SpecifyKind(
                            e.AtualizadoEmUtc,
                            DateTimeKind.Utc
                        ),

                        DataConfirmacaoUtc:
                            e.DataConfirmacaoUtc.HasValue
                                ? DateTime.SpecifyKind(
                                    e.DataConfirmacaoUtc.Value,
                                    DateTimeKind.Utc
                                )
                                : null
                    )
                )

                .ToList();

            return Ok(new ConsultaEquivalenciasProdutosDto(

                Status: "ok",

                Pagina: pagina,

                TamanhoPagina: tamanhoPagina,

                TotalRegistros: totalRegistros,

                TotalPaginas: totalPaginas,

                Equivalencias: equivalencias
            ));
        }

        // ====================================================
        // 2. Criar equivalencia pendente
        // ====================================================

        [HttpPost]
        [RequestSizeLimit(8192)]
        public async Task<IActionResult> Criar(
            [FromBody] CriarEquivalenciaProdutoDto? requisicao,
            CancellationToken cancellationToken = default
        )
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (ObterUsuario() is null)
            {
                return UsuarioNaoAutenticado();
            }

            if (requisicao is null ||
                requisicao.ItemIdA <= 0 ||
                requisicao.ItemIdB <= 0)
            {
                return BadRequest(new
                {
                    status = "invalido",
                    motivo = "identificadores_invalidos"
                });
            }

            if (requisicao.ItemIdA == requisicao.ItemIdB)
            {
                return BadRequest(new
                {
                    status = "invalido",
                    motivo = "mesmo_item"
                });
            }

            var resultado =
                await _persistencia.CriarPendenteAsync(
                    User,
                    requisicao.ItemIdA,
                    requisicao.ItemIdB,
                    cancellationToken
                );

            return MapearResultado(resultado);
        }

        // ====================================================
        // 3. Registrar decisao explicita
        // ====================================================

        [HttpPost("{id:long}/decisao")]
        [RequestSizeLimit(8192)]
        public async Task<IActionResult> RegistrarDecisao(
            long id,
            [FromBody] DecisaoEquivalenciaProdutoDto? requisicao,
            CancellationToken cancellationToken = default
        )
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (ObterUsuario() is null)
            {
                return UsuarioNaoAutenticado();
            }

            if (requisicao is null ||
                id <= 0 ||
                !long.TryParse(
                    requisicao.VersaoEsperada,
                    NumberStyles.None,
                    CultureInfo.InvariantCulture,
                    out long versao
                ) ||
                versao <= 0)
            {
                return BadRequest(new
                {
                    status = "invalido",
                    motivo = "identificador_ou_versao_invalida"
                });
            }

            if (requisicao.Acao != "confirmar" &&
                requisicao.Acao != "rejeitar" &&
                requisicao.Acao != "revogar")
            {
                return BadRequest(new
                {
                    status = "invalido",
                    motivo = "acao_invalida"
                });
            }

            if (requisicao.MotivoDecisao?.Length > 500)
            {
                return BadRequest(new
                {
                    status = "invalido",
                    motivo = "motivo_excede_limite"
                });
            }

            var resultado =
                await _persistencia.RegistrarDecisaoAsync(
                    User,
                    id,
                    versao,
                    requisicao.Acao,
                    requisicao.MotivoDecisao,
                    cancellationToken
                );

            return MapearResultado(resultado);
        }

        // ====================================================
        // 4. Identificacao segura do usuario
        // ====================================================

        private string? ObterUsuario()
        {
            string? usuario =
                AutorizacaoEquivalenciaService
                    .ObterUsuarioId(User);

            if (usuario is null ||
                usuario != usuario.Trim())
            {
                return null;
            }

            return usuario;
        }

        private IActionResult UsuarioNaoAutenticado()
        {
            return Unauthorized(new
            {
                status = "nao_autenticado",
                motivo = "usuario_nao_identificado"
            });
        }

        // ====================================================
        // 5. Status publicos permitidos
        // ====================================================

        private static bool StatusValido(string status)
        {
            return status is
                "pendente"
                or "confirmada"
                or "rejeitada"
                or "revogada";
        }

        // ====================================================
        // 6. Mapeamento do resultado interno
        // ====================================================

        private IActionResult MapearResultado(
            PersistenciaEquivalenciaService
                .ResultadoPersistencia resultado
        )
        {
            if (resultado.Sucesso)
            {
                var resposta =
                    new ResultadoEquivalenciaPublicaDto(
                        Sucesso: true,
                        Status: resultado.Status,
                        Motivo: null,

                        EquivalenciaId:
                            resultado.EquivalenciaId?.ToString(
                                CultureInfo.InvariantCulture
                            ),

                        StatusEquivalencia:
                            resultado.StatusEquivalencia,

                        Versao: resultado.Versao?.ToString(
                            CultureInfo.InvariantCulture
                        )
                    );

                if (resultado.Status == "criado")
                {
                    return StatusCode(
                        StatusCodes.Status201Created,
                        resposta
                    );
                }

                if (resultado.Status == "atualizado")
                {
                    return Ok(resposta);
                }

                return FalhaInterna();
            }

            // Nao publica motivos internos indiscriminadamente.

            string motivo = ObterMotivoPublico(
                resultado.Status,
                resultado.Motivo
            );

            bool podeExporVersao =
                resultado.Status == "conflito"
                &&
                (
                    resultado.Motivo == "versao_desatualizada"
                    ||
                    resultado.Motivo == "equivalencia_ja_existente"
                );

            var erro = new ResultadoEquivalenciaPublicaDto(

                Sucesso: false,

                Status: resultado.Status,

                Motivo: motivo,

                EquivalenciaId: podeExporVersao
                    ? resultado.EquivalenciaId?.ToString(
                        CultureInfo.InvariantCulture
                    )
                    : null,

                StatusEquivalencia: podeExporVersao
                    ? resultado.StatusEquivalencia
                    : null,

                Versao: podeExporVersao
                    ? resultado.Versao?.ToString(
                        CultureInfo.InvariantCulture
                    )
                    : null
            );

            return resultado.Status switch
            {
                "nao_autenticado" =>
                    Unauthorized(erro),

                "invalido" =>
                    BadRequest(erro),

                "nao_encontrado" =>
                    NotFound(erro),

                "conflito" =>
                    Conflict(erro),

                "revisao"
                    when resultado.Motivo ==
                        "motor_indisponivel"
                    =>
                    StatusCode(
                        StatusCodes.Status503ServiceUnavailable,
                        erro
                    ),

                "revisao" =>
                    UnprocessableEntity(erro),

                _ => FalhaInterna()
            };
        }

        // ====================================================
        // 7. Motivos permitidos na resposta publica
        // ====================================================

        private static string ObterMotivoPublico(
            string status,
            string? motivo
        )
        {
            if (status == "nao_encontrado")
            {
                return "recurso_nao_encontrado";
            }

            return motivo switch
            {
                "usuario_nao_identificado" =>
                    motivo,

                "identificadores_invalidos" =>
                    motivo,

                "mesmo_item" =>
                    motivo,

                "identidade_incompleta" =>
                    motivo,

                "identificador_ou_versao_invalida" =>
                    motivo,

                "equivalencia_ja_existente" =>
                    motivo,

                "equivalencia_duplicada" =>
                    motivo,

                "versao_desatualizada" =>
                    motivo,

                "alteracao_concorrente" =>
                    motivo,

                "transicao_nao_permitida" =>
                    motivo,

                "origem_produto_nao_verificada" =>
                    motivo,

                "evidencia_alterada_ou_indisponivel" =>
                    motivo,

                "motor_indisponivel" =>
                    motivo,

                "motor_versao_incompativel" =>
                    motivo,

                _ => status switch
                {
                    "invalido" => "dados_invalidos",

                    "conflito" => "conflito_operacao",

                    "revisao" => "equivalencia_nao_validada",

                    "nao_autenticado" =>
                        "usuario_nao_identificado",

                    _ => "falha_operacao"
                }
            };
        }

        private IActionResult FalhaInterna()
        {
            return StatusCode(
                StatusCodes.Status500InternalServerError,
                new
                {
                    status = "erro",
                    motivo = "falha_operacao"
                }
            );
        }
    }
}