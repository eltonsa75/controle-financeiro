
using System.Collections.Generic;
using System.Security.Claims;
using System.Threading.Tasks;
using Financeiro.Api.Models;
using FinanceiroApi.Controllers;
using Financeiro.Api.Tests.Infrastructure;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Linq;
using Xunit;

namespace Financeiro.Api.Tests.Autorizacao
{
    public class CategoriaConsultaTests
    {
        [Fact]
        public async Task DeveListarCategoriasDoProprioUsuario()
        {
            using var context = TestDbContextFactory.Create();

            const string usuarioId = "usuario-ficticio-001";

            // Prepara os dados fict�cios.
            context.Categorias.AddRange(
                new Categoria
                {
                    Nome = "Alimentacao",
                    UsuarioId = usuarioId,
                    MetaMensal = 500m,
                    CorHex = "#6366F1",
                    Ordem = 1
                },
                new Categoria
                {
                    Nome = "Transporte",
                    UsuarioId = usuarioId,
                    MetaMensal = 300m,
                    CorHex = "#2563EB",
                    Ordem = 2
                }
            );

            await context.SaveChangesAsync();

            context.ChangeTracker.Clear();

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
                                    usuarioId)
                            },
                            "TesteLocal"))
                }
            };

            // Executa a consulta.
            var resultado = await controller.GetCategorias();

            // Valida o retorno.
            var retorno = Assert.IsType<OkObjectResult>(
                resultado);

            Assert.Equal(200, retorno.StatusCode);

            var categorias = Assert.IsType<List<Categoria>>(
                retorno.Value);

            Assert.Equal(2, categorias.Count);

            Assert.All(categorias, categoria =>
            {
                Assert.Equal(usuarioId, categoria.UsuarioId);
                Assert.True(categoria.Id > 0);
            });

            Assert.Contains(categorias, c =>
                c.Nome == "Alimentacao" &&
                c.MetaMensal == 500m);

            Assert.Contains(categorias, c =>
                c.Nome == "Transporte" &&
                c.MetaMensal == 300m);

            Assert.Equal(
                2,
                await context.Categorias.CountAsync());
        }

        [Fact]
        public async Task DeveRejeitarConsultaSemIdentidade()
        {
            using var context = TestDbContextFactory.Create();

            // Prepara uma categoria fict�cia.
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

            context.ChangeTracker.Clear();

            var controller = new CategoriasController(context);

            // Contexto de teste sem identidade.
            controller.ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(
                        new ClaimsIdentity())
                }
            };

            // Executa o m�todo.
            var resultado = await controller.GetCategorias();

            // Valida o retorno.
            var retorno = Assert.IsType<UnauthorizedObjectResult>(
                resultado);

            Assert.Equal(401, retorno.StatusCode);

            Assert.Equal(
                "Usuário não identificado.",
                retorno.Value);

            // Verifica a integridade dos dados.
            context.ChangeTracker.Clear();

            var categoriaPreservada = await context.Categorias
                .AsNoTracking()
                .SingleAsync(c => c.Id == categoriaId);

            Assert.Equal(categoriaId, categoriaPreservada.Id);
            Assert.Equal("Alimentacao", categoriaPreservada.Nome);
            Assert.Equal(500m, categoriaPreservada.MetaMensal);
            Assert.Equal("#6366F1", categoriaPreservada.CorHex);
            Assert.Equal(1, categoriaPreservada.Ordem);

            Assert.Equal(
                "usuario-ficticio-001",
                categoriaPreservada.UsuarioId);

            Assert.Equal(
                1,
                await context.Categorias.CountAsync());
        }


        [Fact]
        public async Task DeveRetornarListaVaziaQuandoNaoExistiremCategorias()
        {
            using var context = TestDbContextFactory.Create();

            const string usuarioId = "usuario-ficticio-001";

            // Garante que o banco de teste esteja vazio.
            Assert.Equal(
                0,
                await context.Categorias.CountAsync());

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
                            usuarioId)
                            },
                            "TesteLocal"))
                }
            };

            // Executa a consulta.
            var resultado = await controller.GetCategorias();

            // Valida o retorno.
            var retorno = Assert.IsType<OkObjectResult>(
                resultado);

            Assert.Equal(200, retorno.StatusCode);

            Assert.NotNull(retorno.Value);

            var categorias = Assert.IsType<List<Categoria>>(
                retorno.Value);

            // A lista deve estar vazia.
            Assert.Empty(categorias);

            // Garante que a consulta n�o criou registros.
            Assert.Equal(
                0,
                await context.Categorias.CountAsync());

            // Garante que n�o existem categorias rastreadas.
            Assert.Empty(
                context.ChangeTracker.Entries<Categoria>());
        }


[Fact]
public async Task DeveRespeitarFiltroDePropriedade()
{
    using var context = TestDbContextFactory.Create();

    const string proprietario = "usuario-ficticio-001";

    context.Categorias.AddRange(
        new Categoria
        {
            Nome = "Alimentacao",
            UsuarioId = proprietario,
            Ordem = 1
        },
        new Categoria
        {
            Nome = "Transporte",
            UsuarioId = proprietario,
            Ordem = 2
        },
        new Categoria
        {
            Nome = "Educacao",
            UsuarioId = "usuario-ficticio-002",
            Ordem = 1
        }
    );

    await context.SaveChangesAsync();

    context.ChangeTracker.Clear();

    var categorias = await context.Categorias
        .AsNoTracking()
        .Where(c => c.UsuarioId == proprietario)
        .OrderBy(c => c.Ordem)
        .ThenBy(c => c.Nome)
        .ToListAsync();

    Assert.Equal(2, categorias.Count);

    Assert.All(categorias, categoria =>
        Assert.Equal(proprietario, categoria.UsuarioId));

    Assert.DoesNotContain(categorias,
        c => c.Nome == "Educacao");

    Assert.Equal(
        3,
        await context.Categorias.CountAsync());
}


        [Fact]
        public async Task DeveRespeitarPoliticaDePropriedadeNaConsulta()
        {
            using var context = TestDbContextFactory.Create();

            const string proprietario = "usuario-ficticio-001";

            var categoriaA = new Categoria
            {
                Nome = "Alimentacao",
                UsuarioId = proprietario,
                MetaMensal = 500m,
                Ordem = 1
            };

            var categoriaB = new Categoria
            {
                Nome = "Transporte",
                UsuarioId = proprietario,
                MetaMensal = 300m,
                Ordem = 2
            };

            context.Categorias.AddRange(
                categoriaA,
                categoriaB,
                new Categoria
                {
                    Nome = "Educacao",
                    UsuarioId = "usuario-ficticio-002",
                    MetaMensal = 800m,
                    Ordem = 3
                });

            await context.SaveChangesAsync();

            context.ChangeTracker.Clear();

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
                            proprietario)
                            },
                            "TesteLocal"))
                }
            };

            var resultado = await controller.GetCategorias();

            var retorno = Assert.IsType<OkObjectResult>(
                resultado);

            Assert.Equal(200, retorno.StatusCode);

            var categorias = Assert.IsType<List<Categoria>>(
                retorno.Value);

            // Valida a pol�tica de propriedade.
            Assert.Equal(2, categorias.Count);

            Assert.All(categorias, categoria =>
                Assert.Equal(proprietario, categoria.UsuarioId));

            Assert.Equal(
                new[] { categoriaA.Id, categoriaB.Id },
                categorias.Select(c => c.Id).ToArray());

            // Confirma que a consulta n�o alterou a persist�ncia.
            Assert.Equal(
                3,
                await context.Categorias.CountAsync());

            Assert.Empty(
                context.ChangeTracker.Entries<Categoria>());
        }


        [Fact]
        public async Task DeveRetornarCategoriasOrdenadasPorOrdemENome()
        {
            using var context = TestDbContextFactory.Create();

            const string usuarioId = "usuario-ficticio-001";

            // Insere categorias fora da ordem esperada.
            context.Categorias.AddRange(
                new Categoria
                {
                    Nome = "Transporte",
                    UsuarioId = usuarioId,
                    Ordem = 3
                },
                new Categoria
                {
                    Nome = "Saude",
                    UsuarioId = usuarioId,
                    Ordem = 2
                },
                new Categoria
                {
                    Nome = "Moradia",
                    UsuarioId = usuarioId,
                    Ordem = 1
                },
                new Categoria
                {
                    Nome = "Educacao",
                    UsuarioId = usuarioId,
                    Ordem = 2
                },
                new Categoria
                {
                    Nome = "Alimentacao",
                    UsuarioId = usuarioId,
                    Ordem = 1
                }
            );

            await context.SaveChangesAsync();

            context.ChangeTracker.Clear();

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
                            usuarioId)
                            },
                            "TesteLocal"))
                }
            };

            // Executa a consulta.
            var resultado = await controller.GetCategorias();

            var retorno = Assert.IsType<OkObjectResult>(
                resultado);

            Assert.Equal(200, retorno.StatusCode);

            var categorias = Assert.IsType<List<Categoria>>(
                retorno.Value);

            Assert.Equal(5, categorias.Count);

            // Valida a ordena��o principal.
            Assert.Equal(
                new[] { 1, 1, 2, 2, 3 },
                categorias.Select(c => c.Ordem).ToArray());

            // Valida a ordena��o secund�ria por nome.
            Assert.Equal(
                new[]
                {
            "Alimentacao",
            "Moradia",
            "Educacao",
            "Saude",
            "Transporte"
                },
                categorias.Select(c => c.Nome).ToArray());

            // Garante que nenhum registro foi alterado
            // em quantidade durante a consulta.
            Assert.Equal(
                5,
                await context.Categorias.CountAsync());

            // Valida o comportamento do AsNoTracking.
            Assert.Empty(
                context.ChangeTracker.Entries<Categoria>());
        }


        [Fact]
        public async Task DevePreservarIntegridadeDosDadosDuranteConsulta()
        {
            using var context = TestDbContextFactory.Create();

            const string usuarioId = "usuario-ficticio-001";

            // Prepara os registros fict�cios.
            context.Categorias.AddRange(
                new Categoria
                {
                    Nome = "Alimentacao",
                    UsuarioId = usuarioId,
                    MetaMensal = 500m,
                    CorHex = "#6366F1",
                    PalavrasChave = "mercado, supermercado",
                    Ordem = 1
                },
                new Categoria
                {
                    Nome = "Transporte",
                    UsuarioId = usuarioId,
                    MetaMensal = 300m,
                    CorHex = "#2563EB",
                    PalavrasChave = "combustivel",
                    Ordem = 2
                }
            );

            await context.SaveChangesAsync();

            context.ChangeTracker.Clear();

            // Captura o estado original dos registros.
            var dadosAntes = await context.Categorias
                .AsNoTracking()
                .OrderBy(c => c.Id)
                .Select(c => new
                {
                    c.Id,
                    c.Nome,
                    c.UsuarioId,
                    c.MetaMensal,
                    c.CorHex,
                    c.PalavrasChave,
                    c.Ordem
                })
                .ToListAsync();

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
                            usuarioId)
                            },
                            "TesteLocal"))
                }
            };

            // Executa tr�s consultas consecutivas.
            for (int i = 0; i < 3; i++)
            {
                var resultado = await controller.GetCategorias();

                var retorno = Assert.IsType<OkObjectResult>(
                    resultado);

                Assert.Equal(200, retorno.StatusCode);

                var categorias = Assert.IsType<List<Categoria>>(
                    retorno.Value);

                Assert.Equal(2, categorias.Count);

                Assert.Empty(
                    context.ChangeTracker.Entries<Categoria>());
            }

            // Captura o estado ap�s as consultas.
            var dadosDepois = await context.Categorias
                .AsNoTracking()
                .OrderBy(c => c.Id)
                .Select(c => new
                {
                    c.Id,
                    c.Nome,
                    c.UsuarioId,
                    c.MetaMensal,
                    c.CorHex,
                    c.PalavrasChave,
                    c.Ordem
                })
                .ToListAsync();

            // Compara todos os campos antes e depois.
            Assert.Equal(dadosAntes.Count, dadosDepois.Count);

            Assert.Equal(
                dadosAntes.ToArray(),
                dadosDepois.ToArray());

            Assert.Equal(
                2,
                await context.Categorias.CountAsync());

            Assert.False(context.ChangeTracker.HasChanges());

            Assert.Empty(
                context.ChangeTracker.Entries<Categoria>());
        }






    }
}
