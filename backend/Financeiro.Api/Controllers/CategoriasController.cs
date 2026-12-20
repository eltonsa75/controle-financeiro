using Financeiro.Api.Models;
using FinanceiroApi.Data;
using FinanceiroApi.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Authorization; // 🎯 OBRIGATÓRIO: Para o [Authorize] funcionar
using System.Security.Claims;

namespace FinanceiroApi.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [Authorize] // 🎯 AQUI: Protege a classe inteira. Qualquer chamada à API sem Token será rejeitada com 401 Unauthorized
    public class CategoriasController : ControllerBase
    {
        private readonly AppDbContext _context;

        public CategoriasController(AppDbContext context)
        {
            _context = context;
        }

        // GET: api/categorias
        [HttpGet]
        public async Task<IActionResult> GetCategorias()
        {
            try
            {
                var usuarioId =
                    User.FindFirst(ClaimTypes.NameIdentifier)?.Value ??
                    User.FindFirst("user_id")?.Value;

                if (string.IsNullOrEmpty(usuarioId))
                {
                    return Unauthorized("Usuário não identificado.");
                }

                var categorias = await _context.Categorias
                    .AsNoTracking()
                    .Where(c => c.UsuarioId == usuarioId)
                    .OrderBy(c => c.Ordem)
                    .ThenBy(c => c.Nome)
                    .ToListAsync();

                return Ok(categorias);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Erro ao listar categorias: {ex.Message}");
                return StatusCode(500, $"Erro interno: {ex.Message}");
            }
        }


        [HttpGet("status")]
        public async Task<IActionResult> GetStatus(
            int mes,
            int ano,
            string tipo = "mensal")
        {
            try
            {
                var usuarioId =
                    User.FindFirst(ClaimTypes.NameIdentifier)?.Value ??
                    User.FindFirst("user_id")?.Value;

                if (string.IsNullOrEmpty(usuarioId))
                {
                    return Unauthorized("Usuário não identificado.");
                }

                var categorias = await _context.Categorias
                    .AsNoTracking()
                    .Where(c => c.UsuarioId == usuarioId)
                    .OrderBy(c => c.Ordem)
                    .ThenBy(c => c.Nome)
                    .ToListAsync();

                var resultado = categorias.Select(c =>
                {
                    // CI-022 - Isolamento dos lançamentos por usuário
                    var query = _context.Lancamentos
                        .AsNoTracking()
                        .Where(l => l.UsuarioId == usuarioId
                                 && l.CategoriaId == c.Id
                                 && l.DataEmissao.Month == mes
                                 && l.DataEmissao.Year == ano);

                    var gastos = query.Sum(l =>
                        (decimal?)Math.Abs(l.Valor)) ?? 0;

                    return new
                    {
                        c.Id,
                        c.Nome,
                        c.Ordem,
                        c.MetaMensal,
                        c.CorHex,
                        c.PalavrasChave,
                        GastoAtual = gastos,
                        Percentual = c.MetaMensal > 0
                            ? (gastos / c.MetaMensal) * 100
                            : 0
                    };
                }).ToList();

                return Ok(resultado);
            }
            catch (Exception ex)
            {
                Console.WriteLine(
                    $"Erro ao carregar status das categorias: {ex.Message}");

                return StatusCode(500,
                    "Erro interno ao carregar categorias.");
            }
        }


        // POST: api/categorias
        [HttpPost]
        public async Task<IActionResult> PostCategoria([FromBody] Categoria model)
        {
            try
            {
                var usuarioId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? User.FindFirst("user_id")?.Value;

                if (string.IsNullOrEmpty(usuarioId))
                {
                    return Unauthorized("Usuário não identificado no token de autenticação.");
                }

                model.UsuarioId = usuarioId;

                // Garante que o identificador seja gerado pelo banco.
                model.Id = 0;

                ModelState.Remove(nameof(model.UsuarioId));

                if (!ModelState.IsValid)
                {
                    return BadRequest(ModelState);
                }

                _context.Categorias.Add(model);
                await _context.SaveChangesAsync();

                return Ok(model);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Erro ao salvar categoria: {ex.Message}");
                return StatusCode(500, $"Erro interno ao salvar: {ex.Message}");
            }
        }

        // PUT: api/categorias/5
        [HttpPut("{id}")]
        public async Task<IActionResult> PutCategoria(
            int id, [FromBody] Categoria model)
        {
            try
            {
                // 1. Identifica o usuário autenticado
                var usuarioId =
                    User.FindFirst(ClaimTypes.NameIdentifier)?.Value ??
                    User.FindFirst("user_id")?.Value;

                if (string.IsNullOrWhiteSpace(usuarioId))
                {
                    return Unauthorized();
                }

                // 2. Valida o identificador
                if (id <= 0 || id != model.Id)
                {
                    return BadRequest(new
                    {
                        mensagem =
                            "O ID da categoria é inválido ou não corresponde ao ID enviado."
                    });
                }

                // 3. Busca a categoria do usuário autenticado
                var categoria = await _context.Categorias
                    .FirstOrDefaultAsync(c =>
                        c.Id == id &&
                        c.UsuarioId == usuarioId);

                if (categoria == null)
                {
                    return NotFound(new
                    {
                        mensagem =
                            "Categoria não encontrada ou sem permissão de edição."
                    });
                }

                // 4. Valida os dados recebidos
                ModelState.Remove(nameof(model.UsuarioId));

                if (!ModelState.IsValid)
                {
                    return BadRequest(ModelState);
                }

                if (string.IsNullOrWhiteSpace(model.Nome))
                {
                    return BadRequest(new
                    {
                        mensagem = "O nome da categoria é obrigatório."
                    });
                }

                // 5. Atualiza somente os campos permitidos
                categoria.Nome = model.Nome.Trim();
                categoria.MetaMensal = model.MetaMensal;
                categoria.CorHex = model.CorHex;
                categoria.PalavrasChave = model.PalavrasChave;
                categoria.Ordem = model.Ordem;

                // O UsuarioId original permanece preservado

                // 6. Persiste as alterações
                await _context.SaveChangesAsync();

                return Ok(categoria);
            }
            catch (DbUpdateConcurrencyException)
            {
                return Conflict(new
                {
                    mensagem =
                        "A categoria foi alterada ou removida durante a operação."
                });
            }
            catch (Exception ex)
            {
                Console.WriteLine(
                    $"Erro ao atualizar categoria: {ex.Message}");

                return StatusCode(500, new
                {
                    mensagem =
                        "Ocorreu um erro interno ao atualizar a categoria."
                });
            }
        }

        // PUT: api/categorias/ordenar
        [HttpPut("ordenar")]
        public async Task<IActionResult> AtualizarOrdemCategorias(
            [FromBody] List<Categoria> categorias)
        {
            try
            {
                var usuarioId =
                    User.FindFirst(ClaimTypes.NameIdentifier)?.Value ??
                    User.FindFirst("user_id")?.Value;

                if (string.IsNullOrEmpty(usuarioId))
                {
                    return Unauthorized("Usuário não identificado.");
                }

                if (categorias == null || categorias.Count == 0)
                {
                    return BadRequest("Nenhuma categoria foi informada.");
                }

                // Valida os identificadores recebidos
                var ids = categorias
                    .Select(c => c.Id)
                    .ToList();

                if (ids.Any(id => id <= 0) ||
                    ids.Count != ids.Distinct().Count())
                {
                    return BadRequest(new
                    {
                        mensagem = "Existem IDs inválidos ou duplicados."
                    });
                }

                // Busca somente categorias do usuário autenticado
                var categoriasBanco = await _context.Categorias
                    .Where(c =>
                        c.UsuarioId == usuarioId &&
                        ids.Contains(c.Id))
                    .ToListAsync();

                // Garante que todas as categorias pertencem ao usuário
                if (categoriasBanco.Count != ids.Count)
                {
                    return NotFound(new
                    {
                        mensagem = "Uma ou mais categorias não foram encontradas ou não estão disponíveis."
                    });
                }

                foreach (var categoriaBanco in categoriasBanco)
                {
                    var categoriaRecebida = categorias
                        .FirstOrDefault(c => c.Id == categoriaBanco.Id);

                    if (categoriaRecebida != null)
                    {
                        categoriaBanco.Ordem = categoriaRecebida.Ordem;
                    }
                }

                await _context.SaveChangesAsync();

                return Ok(new
                {
                    sucesso = true,
                    mensagem = "Ordem das categorias atualizada com sucesso."
                });
            }
            catch (Exception ex)
            {
                Console.WriteLine(
                    $"[ERROR] Erro ao atualizar ordem das categorias: {ex.GetType().Name}");

                return StatusCode(500, new
                {
                    mensagem = "Ocorreu um erro interno ao atualizar a ordem das categorias."
                });
            }
        }

        // DELETE: api/categorias/5
        [HttpDelete("{id}")]
        public async Task<IActionResult> DeleteCategoria(int id)
        {
            // 1. Identifica o usuário autenticado
            var usuarioId =
                User.FindFirst(ClaimTypes.NameIdentifier)?.Value ??
                User.FindFirst("user_id")?.Value;

            if (string.IsNullOrWhiteSpace(usuarioId))
            {
                return Unauthorized();
            }

            // 2. Valida o identificador
            if (id <= 0)
            {
                return BadRequest(new
                {
                    mensagem = "Código da categoria inválido."
                });
            }

            // 3. Busca somente categorias do usuário
            var categoria = await _context.Categorias
                .FirstOrDefaultAsync(c =>
                    c.Id == id &&
                    c.UsuarioId == usuarioId);

            if (categoria == null)
            {
                return NotFound(new
                {
                    mensagem = "Categoria não encontrada."
                });
            }

            // 4. Verifica vínculos com lançamentos
            bool temLancamentos = await _context.Lancamentos
                .AnyAsync(l => l.CategoriaId == id);

            if (temLancamentos)
            {
                return BadRequest(new
                {
                    mensagem =
                        "Não é possível excluir esta categoria pois existem lançamentos vinculados a ela."
                });
            }

            // 5. Verifica vínculos com o estoque
            bool temEstoque = await _context.Estoques
                .AnyAsync(e => e.CategoriaId == id);

            if (temEstoque)
            {
                return BadRequest(new
                {
                    mensagem =
                        "Não é possível excluir esta categoria pois existem produtos vinculados a ela."
                });
            }

            // 6. Verifica vínculos com itens dos lançamentos
            bool temItensLancamento = await _context.ItensLancamento
                .AnyAsync(i => i.CategoriaId == id);

            if (temItensLancamento)
            {
                return BadRequest(new
                {
                    mensagem =
                        "Não é possível excluir esta categoria pois existem itens de lançamentos vinculados a ela."
                });
            }

            // 7. Exclui a categoria
            try
            {
                _context.Categorias.Remove(categoria);
                await _context.SaveChangesAsync();

                return NoContent();
            }
            catch (DbUpdateException)
            {
                return Conflict(new
                {
                    mensagem =
                        "Não foi possível excluir a categoria. Verifique os registros vinculados."
                });
            }
        }
    }
}