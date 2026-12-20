
using System.Security.Claims;
using System.Threading.Tasks;
using Financeiro.Api.Models;
using FinanceiroApi.Controllers;
using Financeiro.Api.Tests.Infrastructure;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System;
using FinanceiroApi.Models;
using System.Threading;
using Microsoft.EntityFrameworkCore.Diagnostics;
using FinanceiroApi.Data;
using Xunit;

namespace Financeiro.Api.Tests.Autorizacao
{
    public class CategoriaExclusaoTests
    {
        [Fact]
        public async Task DeveExcluirCategoriaDoProprioUsuario()
        {
            using var context = TestDbContextFactory.Create();

            var categoria = new Categoria
            {
                Nome = "Alimentacao",
                UsuarioId = "usuario-ficticio-001",
                MetaMensal = 500m,
                Ordem = 1
            };

            context.Categorias.Add(categoria);
            await context.SaveChangesAsync();

            var categoriaId = categoria.Id;

            var controller = new CategoriasController(context);

            controller.ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(
                        new ClaimsIdentity(
                            new[]
                            {
                                new Claim(
                                    ClaimTypes.NameIdentifier,
                                    "usuario-ficticio-001")
                            },
                            "TesteLocal"))
                }
            };

            var resultado = await controller
                .DeleteCategoria(categoriaId);

            Assert.IsType<NoContentResult>(resultado);

            context.ChangeTracker.Clear();

            var categoriaExcluida = await context.Categorias
                .AsNoTracking()
                .SingleOrDefaultAsync(c => c.Id == categoriaId);

            Assert.Null(categoriaExcluida);

            Assert.Equal(
                0,
                await context.Categorias.CountAsync());
        }

        [Fact]
        public async Task DeveRejeitarExclusaoSemIdentidade()
        {
            using var context = TestDbContextFactory.Create();

            var categoria = new Categoria
            {
                Nome = "Alimentacao",
                UsuarioId = "usuario-ficticio-001",
                MetaMensal = 500m,
                CorHex = "#6366F1",
                Ordem = 1
            };

            context.Categorias.Add(categoria);
            await context.SaveChangesAsync();

            var categoriaId = categoria.Id;

            var controller = new CategoriasController(context);

            controller.ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(
                        new ClaimsIdentity())
                }
            };

            var resultado = await controller
                .DeleteCategoria(categoriaId);

            Assert.IsType<UnauthorizedResult>(resultado);

            context.ChangeTracker.Clear();

            var categoriaPreservada = await context.Categorias
                .AsNoTracking()
                .SingleAsync(c => c.Id == categoriaId);

            Assert.Equal(categoriaId, categoriaPreservada.Id);
            Assert.Equal("Alimentacao", categoriaPreservada.Nome);
            Assert.Equal(
                "usuario-ficticio-001",
                categoriaPreservada.UsuarioId);

            Assert.Equal(500m, categoriaPreservada.MetaMensal);
            Assert.Equal("#6366F1", categoriaPreservada.CorHex);
            Assert.Equal(1, categoriaPreservada.Ordem);

            Assert.Equal(1, await context.Categorias.CountAsync());
        }


        [Fact]
        public async Task DeveRejeitarExclusaoDeCategoriaInexistente()
        {
            using var context = TestDbContextFactory.Create();

            var categoria = new Categoria
            {
                Nome = "Alimentacao",
                UsuarioId = "usuario-ficticio-001",
                MetaMensal = 500m,
                CorHex = "#6366F1",
                Ordem = 1
            };

            context.Categorias.Add(categoria);
            await context.SaveChangesAsync();

            var categoriaId = categoria.Id;
            var idInexistente = categoriaId + 1;

            var controller = new CategoriasController(context);

            controller.ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(
                        new ClaimsIdentity(
                            new[]
                            {
                        new Claim(
                            ClaimTypes.NameIdentifier,
                            "usuario-ficticio-001")
                            },
                            "TesteLocal"))
                }
            };

            var resultado = await controller
                .DeleteCategoria(idInexistente);

            Assert.IsType<NotFoundObjectResult>(resultado);

            context.ChangeTracker.Clear();

            var categoriaPreservada = await context.Categorias
                .AsNoTracking()
                .SingleAsync(c => c.Id == categoriaId);

            Assert.Equal(categoriaId, categoriaPreservada.Id);
            Assert.Equal("Alimentacao", categoriaPreservada.Nome);

            Assert.Equal(
                "usuario-ficticio-001",
                categoriaPreservada.UsuarioId);

            Assert.Equal(500m, categoriaPreservada.MetaMensal);
            Assert.Equal("#6366F1", categoriaPreservada.CorHex);
            Assert.Equal(1, categoriaPreservada.Ordem);

            Assert.False(await context.Categorias
                .AnyAsync(c => c.Id == idInexistente));

            Assert.Equal(1, await context.Categorias.CountAsync());
        }

        [Fact]
        public async Task DevePreservarCategoriaQuandoExclusaoNaoAutorizada()
        {
            using var context = TestDbContextFactory.Create();

            var categoriaA = new Categoria
            {
                Nome = "Alimentacao",
                UsuarioId = "usuario-ficticio-001",
                MetaMensal = 500m,
                CorHex = "#6366F1",
                Ordem = 1
            };

            var categoriaB = new Categoria
            {
                Nome = "Transporte",
                UsuarioId = "usuario-ficticio-002",
                MetaMensal = 300m,
                CorHex = "#2563EB",
                Ordem = 2
            };

            context.Categorias.AddRange(categoriaA, categoriaB);
            await context.SaveChangesAsync();

            var controller = new CategoriasController(context);

            controller.ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(
                        new ClaimsIdentity(
                            new[]
                            {
                        new Claim(
                            ClaimTypes.NameIdentifier,
                            "usuario-ficticio-001")
                            },
                            "TesteLocal"))
                }
            };

            // Validação unitária da política de propriedade.
            var resultado = await controller
                .DeleteCategoria(categoriaB.Id);

            Assert.IsType<NotFoundObjectResult>(resultado);

            context.ChangeTracker.Clear();

            var salvoA = await context.Categorias
                .AsNoTracking()
                .SingleAsync(c => c.Id == categoriaA.Id);

            var salvoB = await context.Categorias
                .AsNoTracking()
                .SingleAsync(c => c.Id == categoriaB.Id);

            Assert.Equal("Alimentacao", salvoA.Nome);
            Assert.Equal("usuario-ficticio-001", salvoA.UsuarioId);
            Assert.Equal(500m, salvoA.MetaMensal);
            Assert.Equal("#6366F1", salvoA.CorHex);
            Assert.Equal(1, salvoA.Ordem);

            Assert.Equal("Transporte", salvoB.Nome);
            Assert.Equal("usuario-ficticio-002", salvoB.UsuarioId);
            Assert.Equal(300m, salvoB.MetaMensal);
            Assert.Equal("#2563EB", salvoB.CorHex);
            Assert.Equal(2, salvoB.Ordem);

            Assert.Equal(2, await context.Categorias.CountAsync());
        }


        [Fact]
        public async Task DeveImpedirExclusaoDeCategoriaComLancamentos()
        {
            using var context = TestDbContextFactory.Create();

            var categoria = new Categoria
            {
                Nome = "Alimentacao",
                UsuarioId = "usuario-ficticio-001",
                MetaMensal = 500m,
                Ordem = 1
            };

            context.Categorias.Add(categoria);
            await context.SaveChangesAsync();

            var lancamento = new Lancamento
            {
                Descricao = "Compra ficticia",
                Valor = 150m,
                Tipo = "Despesa",
                Data = DateTime.Today,
                DataEmissao = DateTime.Today,
                DataImportacao = DateTime.Now,
                UsuarioId = "usuario-ficticio-001",
                CategoriaId = categoria.Id
            };

            context.Lancamentos.Add(lancamento);
            await context.SaveChangesAsync();

            var controller = new CategoriasController(context);

            controller.ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(
                        new ClaimsIdentity(
                            new[]
                            {
                        new Claim(
                            ClaimTypes.NameIdentifier,
                            "usuario-ficticio-001")
                            },
                            "TesteLocal"))
                }
            };

            var resultado = await controller
                .DeleteCategoria(categoria.Id);

            Assert.IsType<BadRequestObjectResult>(resultado);

            context.ChangeTracker.Clear();

            var categoriaSalva = await context.Categorias
                .AsNoTracking()
                .SingleAsync(c => c.Id == categoria.Id);

            var lancamentoSalvo = await context.Lancamentos
                .AsNoTracking()
                .SingleAsync(l => l.Id == lancamento.Id);

            Assert.Equal("Alimentacao", categoriaSalva.Nome);
            Assert.Equal(500m, categoriaSalva.MetaMensal);
            Assert.Equal(1, categoriaSalva.Ordem);
            Assert.Equal("usuario-ficticio-001", categoriaSalva.UsuarioId);

            Assert.Equal(categoria.Id, lancamentoSalvo.CategoriaId);
            Assert.Equal(150m, lancamentoSalvo.Valor);
            Assert.Equal("Compra ficticia", lancamentoSalvo.Descricao);
            Assert.Equal("usuario-ficticio-001", lancamentoSalvo.UsuarioId);

            Assert.Equal(1, await context.Categorias.CountAsync());
            Assert.Equal(1, await context.Lancamentos.CountAsync());
        }


        [Fact]
        public async Task DeveImpedirExclusaoDeCategoriaComEstoque()
        {
            using var context = TestDbContextFactory.Create();

            var categoria = new Categoria
            {
                Nome = "Alimentacao",
                UsuarioId = "usuario-ficticio-001",
                MetaMensal = 500m,
                Ordem = 1
            };

            context.Categorias.Add(categoria);
            await context.SaveChangesAsync();

            var estoque = new Estoque
            {
                Nome = "Produto ficticio",
                QuantidadeAtual = 10m,
                QuantidadeMinima = 2m,
                UnidadeMedida = "un",
                CategoriaId = categoria.Id,
                Ativo = true,
                UsuarioId = "usuario-ficticio-001"
            };

            context.Estoques.Add(estoque);
            await context.SaveChangesAsync();

            var controller = new CategoriasController(context);

            controller.ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(
                        new ClaimsIdentity(
                            new[]
                            {
                        new Claim(
                            ClaimTypes.NameIdentifier,
                            "usuario-ficticio-001")
                            },
                            "TesteLocal"))
                }
            };

            var resultado = await controller
                .DeleteCategoria(categoria.Id);

            Assert.IsType<BadRequestObjectResult>(resultado);

            context.ChangeTracker.Clear();

            var categoriaSalva = await context.Categorias
                .AsNoTracking()
                .SingleAsync(c => c.Id == categoria.Id);

            var estoqueSalvo = await context.Estoques
                .AsNoTracking()
                .SingleAsync(e => e.Id == estoque.Id);

            Assert.Equal("Alimentacao", categoriaSalva.Nome);
            Assert.Equal(500m, categoriaSalva.MetaMensal);
            Assert.Equal(1, categoriaSalva.Ordem);
            Assert.Equal("usuario-ficticio-001", categoriaSalva.UsuarioId);

            Assert.Equal(categoria.Id, estoqueSalvo.CategoriaId);
            Assert.Equal("Produto ficticio", estoqueSalvo.Nome);
            Assert.Equal(10m, estoqueSalvo.QuantidadeAtual);
            Assert.Equal(2m, estoqueSalvo.QuantidadeMinima);
            Assert.Equal("un", estoqueSalvo.UnidadeMedida);
            Assert.Equal("usuario-ficticio-001", estoqueSalvo.UsuarioId);
            Assert.True(estoqueSalvo.Ativo);

            Assert.Equal(1, await context.Categorias.CountAsync());
            Assert.Equal(1, await context.Estoques.CountAsync());
        }


        [Fact]
        public async Task DeveImpedirExclusaoDeCategoriaComItensLancamento()
        {
            using var context = TestDbContextFactory.Create();

            var categoriaLancamento = new Categoria
            {
                Nome = "Compras",
                UsuarioId = "usuario-ficticio-001",
                Ordem = 1
            };

            var categoriaItem = new Categoria
            {
                Nome = "Alimentacao",
                UsuarioId = "usuario-ficticio-001",
                MetaMensal = 500m,
                Ordem = 2
            };

            context.Categorias.AddRange(
                categoriaLancamento,
                categoriaItem);

            await context.SaveChangesAsync();

            var lancamento = new Lancamento
            {
                Descricao = "Compra ficticia",
                Valor = 50m,
                Tipo = "Despesa",
                Data = DateTime.Today,
                DataEmissao = DateTime.Today,
                DataImportacao = DateTime.Now,
                UsuarioId = "usuario-ficticio-001",
                CategoriaId = categoriaLancamento.Id
            };

            context.Lancamentos.Add(lancamento);
            await context.SaveChangesAsync();

            var item = new ItemLancamento
            {
                Descricao = "Item ficticio",
                DescricaoNormalizada = "ITEM FICTICIO",
                Preco = 25m,
                Quantidade = 2,
                Categoria = "Alimentacao",
                Unidade = "un",
                Comprado = true,
                CategoriaId = categoriaItem.Id,
                LancamentoId = lancamento.Id,
                UsuarioId = "usuario-ficticio-001"
            };

            context.ItensLancamento.Add(item);
            await context.SaveChangesAsync();

            var controller = new CategoriasController(context);

            controller.ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(
                        new ClaimsIdentity(
                            new[]
                            {
                        new Claim(
                            ClaimTypes.NameIdentifier,
                            "usuario-ficticio-001")
                            },
                            "TesteLocal"))
                }
            };

            // Confirma que somente a regra de itens se aplica.
            Assert.False(await context.Lancamentos
                .AnyAsync(l => l.CategoriaId == categoriaItem.Id));

            Assert.False(await context.Estoques
                .AnyAsync(e => e.CategoriaId == categoriaItem.Id));

            Assert.True(await context.ItensLancamento
                .AnyAsync(i => i.CategoriaId == categoriaItem.Id));

            var resultado = await controller
                .DeleteCategoria(categoriaItem.Id);

            Assert.IsType<BadRequestObjectResult>(resultado);

            context.ChangeTracker.Clear();

            var categoriaSalva = await context.Categorias
                .AsNoTracking()
                .SingleAsync(c => c.Id == categoriaItem.Id);

            var lancamentoSalvo = await context.Lancamentos
                .AsNoTracking()
                .SingleAsync(l => l.Id == lancamento.Id);

            var itemSalvo = await context.ItensLancamento
                .AsNoTracking()
                .SingleAsync(i => i.Id == item.Id);

            Assert.Equal("Alimentacao", categoriaSalva.Nome);
            Assert.Equal(500m, categoriaSalva.MetaMensal);
            Assert.Equal(2, categoriaSalva.Ordem);
            Assert.Equal("usuario-ficticio-001", categoriaSalva.UsuarioId);

            Assert.Equal(
                categoriaLancamento.Id,
                lancamentoSalvo.CategoriaId);

            Assert.Equal(50m, lancamentoSalvo.Valor);
            Assert.Equal("usuario-ficticio-001", lancamentoSalvo.UsuarioId);

            Assert.Equal(categoriaItem.Id, itemSalvo.CategoriaId);
            Assert.Equal(lancamento.Id, itemSalvo.LancamentoId);
            Assert.Equal("Item ficticio", itemSalvo.Descricao);
            Assert.Equal(25m, itemSalvo.Preco);
            Assert.Equal(2d, itemSalvo.Quantidade);
            Assert.Equal("un", itemSalvo.Unidade);
            Assert.Equal("usuario-ficticio-001", itemSalvo.UsuarioId);
            Assert.True(itemSalvo.Comprado);

            Assert.Equal(2, await context.Categorias.CountAsync());
            Assert.Equal(1, await context.Lancamentos.CountAsync());
            Assert.Equal(1, await context.ItensLancamento.CountAsync());
        }


        [Theory]
        [InlineData(0)]
        [InlineData(-1)]
        public async Task DeveRejeitarExclusaoComIdInvalido(int idInvalido)
        {
            using var context = TestDbContextFactory.Create();

            var categoria = new Categoria
            {
                Nome = "Alimentacao",
                UsuarioId = "usuario-ficticio-001",
                MetaMensal = 500m,
                CorHex = "#6366F1",
                Ordem = 1
            };

            context.Categorias.Add(categoria);
            await context.SaveChangesAsync();

            var categoriaId = categoria.Id;

            var controller = new CategoriasController(context);

            controller.ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(
                        new ClaimsIdentity(
                            new[]
                            {
                        new Claim(
                            ClaimTypes.NameIdentifier,
                            "usuario-ficticio-001")
                            },
                            "TesteLocal"))
                }
            };

            var resultado = await controller
                .DeleteCategoria(idInvalido);

            Assert.IsType<BadRequestObjectResult>(resultado);

            context.ChangeTracker.Clear();

            var categoriaPreservada = await context.Categorias
                .AsNoTracking()
                .SingleAsync(c => c.Id == categoriaId);

            Assert.Equal(categoriaId, categoriaPreservada.Id);
            Assert.Equal("Alimentacao", categoriaPreservada.Nome);
            Assert.Equal(
                "usuario-ficticio-001",
                categoriaPreservada.UsuarioId);

            Assert.Equal(500m, categoriaPreservada.MetaMensal);
            Assert.Equal("#6366F1", categoriaPreservada.CorHex);
            Assert.Equal(1, categoriaPreservada.Ordem);

            Assert.Equal(1, await context.Categorias.CountAsync());
        }


        private sealed class FalhaExclusaoInterceptor
            : SaveChangesInterceptor
        {
            public bool SimularFalha { get; set; }

            public override ValueTask<InterceptionResult<int>>
                SavingChangesAsync(
                    DbContextEventData eventData,
                    InterceptionResult<int> result,
                    CancellationToken cancellationToken = default)
            {
                if (SimularFalha)
                {
                    throw new DbUpdateException(
                        "Falha de persistencia simulada para teste.");
                }

                return base.SavingChangesAsync(
                    eventData,
                    result,
                    cancellationToken);
            }
        }


        [Fact]
        public async Task DeveRetornarConflictQuandoExclusaoFalhar()
        {
            var interceptor = new FalhaExclusaoInterceptor();

            var options = new DbContextOptionsBuilder<AppDbContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString())
                .AddInterceptors(interceptor)
                .Options;

            using var context = new AppDbContext(options);

            await context.Database.EnsureCreatedAsync();

            var categoria = new Categoria
            {
                Nome = "Alimentacao",
                UsuarioId = "usuario-ficticio-001",
                MetaMensal = 500m,
                CorHex = "#6366F1",
                Ordem = 1
            };

            context.Categorias.Add(categoria);
            await context.SaveChangesAsync();

            var categoriaId = categoria.Id;

            var controller = new CategoriasController(context);

            controller.ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(
                        new ClaimsIdentity(
                            new[]
                            {
                        new Claim(
                            ClaimTypes.NameIdentifier,
                            "usuario-ficticio-001")
                            },
                            "TesteLocal"))
                }
            };

            // Ativa a falha controlada somente apos criar os dados.
            interceptor.SimularFalha = true;

            var resultado = await controller
                .DeleteCategoria(categoriaId);

            Assert.IsType<ConflictObjectResult>(resultado);

            interceptor.SimularFalha = false;

            context.ChangeTracker.Clear();

            var categoriaPreservada = await context.Categorias
                .AsNoTracking()
                .SingleAsync(c => c.Id == categoriaId);

            Assert.Equal(categoriaId, categoriaPreservada.Id);
            Assert.Equal("Alimentacao", categoriaPreservada.Nome);
            Assert.Equal(
                "usuario-ficticio-001",
                categoriaPreservada.UsuarioId);

            Assert.Equal(500m, categoriaPreservada.MetaMensal);
            Assert.Equal("#6366F1", categoriaPreservada.CorHex);
            Assert.Equal(1, categoriaPreservada.Ordem);

            Assert.Equal(1, await context.Categorias.CountAsync());
        }





    }
}
