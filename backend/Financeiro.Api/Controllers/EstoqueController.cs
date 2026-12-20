using Financeiro.Api.Models.DTO;
using FinanceiroApi.Data;
using FinanceiroApi.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace FinanceiroApi.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [Authorize] // Proteção estrita por token JWT do Firebase
    public class EstoqueController : ControllerBase
    {
        private readonly AppDbContext _context;

        public EstoqueController(AppDbContext context)
        {
            _context = context;
        }

        // GET: api/estoque
        [HttpGet]
        public async Task<IActionResult> GetEstoque()
        {
            var usuarioId = ObtemUsuarioId();

            var estoque = await _context.Estoques
                .Include(e => e.Categoria) // Traz os dados da categoria associada
                .AsNoTracking()
                .Where(e => e.UsuarioId == usuarioId && e.Ativo)
                .OrderBy(e => e.Nome)
                .ToListAsync();

            return Ok(estoque);
        }

        // POST: api/estoque
        [HttpPost]
        public async Task<IActionResult> PostEstoque(
            [FromBody] EstoqueDto dto)
        {
            // 1. Identifica o usuário autenticado
            var usuarioId = ObtemUsuarioId();

            if (string.IsNullOrWhiteSpace(usuarioId))
            {
                return Unauthorized();
            }

            // 2. Valida os dados recebidos
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            // 3. Verifica se a categoria pertence ao usuário
            var categoriaValida = await _context.Categorias
                .AnyAsync(c =>
                    c.Id == dto.CategoriaId &&
                    c.UsuarioId == usuarioId);

            if (!categoriaValida)
            {
                return BadRequest(new
                {
                    mensagem = "Categoria inválida ou sem permissão de acesso."
                });
            }

            // 4. Cria o produto
            var estoque = new Estoque
            {
                Nome = dto.Nome.Trim(),
                QuantidadeAtual = dto.QuantidadeAtual,
                QuantidadeMinima = dto.QuantidadeMinima,
                UnidadeMedida = dto.UnidadeMedida,
                CategoriaId = dto.CategoriaId,
                UsuarioId = usuarioId,
                Ativo = true
            };

            // 5. Persiste o produto
            _context.Estoques.Add(estoque);
            await _context.SaveChangesAsync();

            return CreatedAtAction(
                nameof(GetEstoque),
                new { id = estoque.Id },
                estoque);
        }

        // PUT: api/estoque/5
        [HttpPut("{id:int}")]
        public async Task<IActionResult> PutEstoque(
            int id,
            [FromBody] EstoqueDto dto)
        {
            // 1. Identifica o usuário autenticado
            var usuarioId = ObtemUsuarioId();

            if (string.IsNullOrWhiteSpace(usuarioId))
            {
                return Unauthorized();
            }

            // 2. Valida o identificador
            if (id <= 0)
            {
                return BadRequest(new
                {
                    mensagem = "Código do produto inválido."
                });
            }

            // 3. Valida os dados recebidos
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            // 4. Busca o produto ativo do usuário
            var item = await _context.Estoques
                .FirstOrDefaultAsync(e =>
                    e.Id == id &&
                    e.UsuarioId == usuarioId &&
                    e.Ativo);

            if (item == null)
            {
                return NotFound(new
                {
                    mensagem = "Produto não encontrado ou inativo."
                });
            }

            // 5. Protege a unidade de medida
            if (!string.Equals(
                item.UnidadeMedida,
                dto.UnidadeMedida,
                StringComparison.OrdinalIgnoreCase))
            {
                return BadRequest(new
                {
                    mensagem =
                        "Não é permitido alterar a unidade de medida de um produto existente."
                });
            }

            // 6. Valida o proprietário da categoria
            var categoriaValida = await _context.Categorias
                .AnyAsync(c =>
                    c.Id == dto.CategoriaId &&
                    c.UsuarioId == usuarioId);

            if (!categoriaValida)
            {
                return BadRequest(new
                {
                    mensagem =
                        "Categoria inválida ou sem permissão de acesso."
                });
            }

            // 7. Atualiza somente os campos permitidos
            item.Nome = dto.Nome.Trim();
            item.QuantidadeMinima = dto.QuantidadeMinima;
            item.CategoriaId = dto.CategoriaId;

            // 8. Preserva os campos controlados pelo sistema:
            // item.Id
            // item.UsuarioId
            // item.Ativo
            // item.QuantidadeAtual
            // item.UnidadeMedida

            await _context.SaveChangesAsync();

            return Ok(item);
        }

        // 🎯 DIFERENCIAL: Atualização rápida de quantidade (+1 ou -1) direto na linha da tabela
        // PATCH: api/estoque/5/ajustar?valor=-1
        // ============================================================
        // CI-022 - AJUSTE DE ESTOQUE COM HISTÓRICO DE MOVIMENTAÇÃO
        // ============================================================

        [HttpPatch("{id}/ajustar")]
        public async Task<IActionResult> AjustarQuantidade(
            int id,
            [FromQuery] decimal valor)
        {
            var usuarioId = ObtemUsuarioId();

            // 1. Valida o usuário autenticado
            if (string.IsNullOrWhiteSpace(usuarioId))
            {
                return Unauthorized();
            }

            // 2. Valida o identificador do produto
            if (id <= 0)
            {
                return BadRequest(new
                {
                    mensagem = "Código do produto inválido."
                });
            }

            // 3. Valida a quantidade informada
            if (valor == 0 ||
                valor != Math.Round(valor, 3) ||
                Math.Abs(valor) > 999999999.999m)
            {
                return BadRequest(new
                {
                    mensagem = "Quantidade de ajuste inválida."
                });
            }

            // 4. Busca somente produtos ativos do usuário
            var item = await _context.Estoques
                .FirstOrDefaultAsync(e =>
                    e.Id == id &&
                    e.UsuarioId == usuarioId &&
                    e.Ativo);

            if (item == null)
            {
                return NotFound(new
                {
                    mensagem = "Produto não encontrado ou inativo."
                });
            }

            // 5. Preserva a quantidade anterior
            decimal quantidadeAnterior = item.QuantidadeAtual;

            // 6. Calcula a nova quantidade
            decimal quantidadePosterior =
                Math.Max(0m, quantidadeAnterior + valor);

            // 7. Valida o limite do DECIMAL(12,3)
            if (quantidadePosterior > 999999999.999m)
            {
                return BadRequest(new
                {
                    mensagem = "Quantidade acima do limite permitido."
                });
            }

            // 8. Calcula a movimentação efetivamente realizada
            decimal quantidadeMovimentada =
                quantidadePosterior - quantidadeAnterior;

            if (quantidadeMovimentada == 0)
            {
                return Ok(item);
            }

            // 9. Atualiza o estoque
            item.QuantidadeAtual = quantidadePosterior;

            // 10. Registra o histórico
            var movimentacao = new EstoqueMovimentacao
            {
                EstoqueId = item.Id,
                LancamentoId = null,
                UsuarioId = usuarioId,

                Tipo = quantidadeMovimentada > 0
                    ? "Entrada"
                    : "Saida",

                Origem = "Manual",

                Quantidade = Math.Abs(quantidadeMovimentada),
                QuantidadeAnterior = quantidadeAnterior,
                QuantidadePosterior = quantidadePosterior,

                DataMovimentacao = DateTime.UtcNow,

                Observacao =
                    $"Ajuste manual do produto '{item.Nome}'."
            };

            _context.EstoqueMovimentacoes.Add(movimentacao);

            // 11. Persiste estoque e histórico juntos
            await _context.SaveChangesAsync();

            return Ok(item);
        }

        // DELETE: api/estoque/5
        [HttpDelete("{id:int}")]
        public async Task<IActionResult> DeleteEstoque(int id)
        {
            var usuarioId = ObtemUsuarioId();

            // Valida o usuário autenticado
            if (string.IsNullOrWhiteSpace(usuarioId))
            {
                return Unauthorized();
            }

            if (id <= 0)
            {
                return BadRequest(new
                {
                    mensagem = "Código do produto inválido."
                });
            }

            // Localiza o produto do usuário autenticado
            var item = await _context.Estoques
                .FirstOrDefaultAsync(e =>
                    e.Id == id &&
                    e.UsuarioId == usuarioId);

            if (item == null)
            {
                return NotFound(new
                {
                    mensagem = "Produto não encontrado no seu estoque."
                });
            }

            if (!item.Ativo)
            {
                return Conflict(new
                {
                    mensagem = "Este produto já foi removido do estoque."
                });
            }

            // Exclusão lógica: mantém o produto no banco
            item.Ativo = false;

            // Registra a exclusão no histórico
            var movimentacao = new EstoqueMovimentacao
            {
                EstoqueId = item.Id,
                UsuarioId = usuarioId,

                Tipo = "Exclusao",
                Origem = "Manual",

                Quantidade = 0,
                QuantidadeAnterior = item.QuantidadeAtual,
                QuantidadePosterior = item.QuantidadeAtual,

                DataMovimentacao = DateTime.UtcNow,

                Observacao = $"Produto '{item.Nome}' removido da lista de estoque."
            };

            _context.EstoqueMovimentacoes.Add(movimentacao);

            try
            {
                // Salva a exclusão lógica e o histórico juntos
                await _context.SaveChangesAsync();

                return NoContent();
            }
            catch (DbUpdateException)
            {
                return StatusCode(500, new
                {
                    mensagem = "Não foi possível registrar a exclusão do produto."
                });
            }
        }

        // Método auxiliar privado para extrair a identidade do Firebase de forma limpa
        private string ObtemUsuarioId()
        {
            return User.FindFirst(ClaimTypes.NameIdentifier)?.Value
                ?? User.FindFirst("user_id")?.Value
                ?? string.Empty;
        }
    }
}