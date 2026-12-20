
using System.Collections.Generic;
using System.Security.Claims;
using System.Threading.Tasks;
using Financeiro.Api.Models;
using FinanceiroApi.Controllers;
using Financeiro.Api.Tests.Infrastructure;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Financeiro.Api.Tests.Autorizacao
{
    public class CategoriaOrdenacaoTests
    {
        [Fact]
        public async Task DeveAtualizarOrdemDasCategorias()
        {
            using var context = TestDbContextFactory.Create();

            var categoriaA = new Categoria
            {
                Nome = "Alimentacao",
                UsuarioId = "usuario-ficticio-001",
                MetaMensal = 500m,
                Ordem = 1
            };

            var categoriaB = new Categoria
            {
                Nome = "Transporte",
                UsuarioId = "usuario-ficticio-001",
                MetaMensal = 300m,
                Ordem = 2
            };

            context.Categorias.AddRange(
                categoriaA, categoriaB);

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

            var categorias = new List<Categoria>
            {
                new Categoria
                {
                    Id = categoriaA.Id,
                    Ordem = 2
                },
                new Categoria
                {
                    Id = categoriaB.Id,
                    Ordem = 1
                }
            };

            var resultado = await controller
                .AtualizarOrdemCategorias(categorias);

            Assert.IsType<OkObjectResult>(resultado);

            context.ChangeTracker.Clear();

            var salvoA = await context.Categorias
                .AsNoTracking()
                .SingleAsync(c => c.Id == categoriaA.Id);

            var salvoB = await context.Categorias
                .AsNoTracking()
                .SingleAsync(c => c.Id == categoriaB.Id);

            Assert.Equal(2, salvoA.Ordem);
            Assert.Equal(1, salvoB.Ordem);

            Assert.Equal("Alimentacao", salvoA.Nome);
            Assert.Equal("Transporte", salvoB.Nome);

            Assert.Equal(500m, salvoA.MetaMensal);
            Assert.Equal(300m, salvoB.MetaMensal);

            Assert.Equal("usuario-ficticio-001", salvoA.UsuarioId);
            Assert.Equal("usuario-ficticio-001", salvoB.UsuarioId);

            Assert.Equal(2, await context.Categorias.CountAsync());
        }


        [Fact]
        public async Task DeveRejeitarListaVazia()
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

            var categorias = new List<Categoria>();

            var resultado = await controller
                .AtualizarOrdemCategorias(categorias);

            Assert.IsType<BadRequestObjectResult>(resultado);

            context.ChangeTracker.Clear();

            var salvo = await context.Categorias
                .AsNoTracking()
                .SingleAsync();

            Assert.Equal(categoria.Id, salvo.Id);
            Assert.Equal("Alimentacao", salvo.Nome);
            Assert.Equal("usuario-ficticio-001", salvo.UsuarioId);
            Assert.Equal(500m, salvo.MetaMensal);
            Assert.Equal(1, salvo.Ordem);

            Assert.Equal(1, await context.Categorias.CountAsync());
        }


        [Fact]
        public async Task DeveRejeitarIdsDuplicados()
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

            var categorias = new List<Categoria>
    {
        new Categoria
        {
            Id = categoria.Id,
            Ordem = 2
        },
        new Categoria
        {
            Id = categoria.Id,
            Ordem = 3
        }
    };

            var resultado = await controller
                .AtualizarOrdemCategorias(categorias);

            Assert.IsType<BadRequestObjectResult>(resultado);

            context.ChangeTracker.Clear();

            var salvo = await context.Categorias
                .AsNoTracking()
                .SingleAsync();

            Assert.Equal(categoria.Id, salvo.Id);
            Assert.Equal("Alimentacao", salvo.Nome);
            Assert.Equal("usuario-ficticio-001", salvo.UsuarioId);
            Assert.Equal(500m, salvo.MetaMensal);
            Assert.Equal(1, salvo.Ordem);

            Assert.Equal(1, await context.Categorias.CountAsync());
        }


        [Theory]
        [InlineData(0)]
        [InlineData(-1)]
        public async Task DeveRejeitarIdsInvalidos(int idInvalido)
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

            var categorias = new List<Categoria>
    {
        new Categoria
        {
            Id = idInvalido,
            Ordem = 2
        }
    };

            var resultado = await controller
                .AtualizarOrdemCategorias(categorias);

            Assert.IsType<BadRequestObjectResult>(resultado);

            context.ChangeTracker.Clear();

            var salvo = await context.Categorias
                .AsNoTracking()
                .SingleAsync();

            Assert.Equal(categoria.Id, salvo.Id);
            Assert.Equal("Alimentacao", salvo.Nome);
            Assert.Equal("usuario-ficticio-001", salvo.UsuarioId);
            Assert.Equal(500m, salvo.MetaMensal);
            Assert.Equal(1, salvo.Ordem);

            Assert.Equal(1, await context.Categorias.CountAsync());
        }


        [Fact]
        public async Task DevePreservarOrdemQuandoCategoriaIndisponivel()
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

            var categorias = new List<Categoria>
    {
        new Categoria
        {
            Id = categoria.Id,
            Ordem = 2
        },
        new Categoria
        {
            Id = categoria.Id + 1,
            Ordem = 1
        }
    };

            var resultado = await controller
                .AtualizarOrdemCategorias(categorias);

            Assert.IsType<NotFoundObjectResult>(resultado);

            context.ChangeTracker.Clear();

            var salvo = await context.Categorias
                .AsNoTracking()
                .SingleAsync();

            Assert.Equal(categoria.Id, salvo.Id);
            Assert.Equal("Alimentacao", salvo.Nome);
            Assert.Equal("usuario-ficticio-001", salvo.UsuarioId);
            Assert.Equal(500m, salvo.MetaMensal);
            Assert.Equal(1, salvo.Ordem);

            Assert.Equal(1, await context.Categorias.CountAsync());
        }


        [Fact]
        public async Task DevePersistirOrdenacoesConsecutivas()
        {
            using var context = TestDbContextFactory.Create();

            var categoriaA = new Categoria
            {
                Nome = "Alimentacao",
                UsuarioId = "usuario-ficticio-001",
                Ordem = 1
            };

            var categoriaB = new Categoria
            {
                Nome = "Transporte",
                UsuarioId = "usuario-ficticio-001",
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

            var primeiraOrdenacao = new List<Categoria>
    {
        new Categoria { Id = categoriaA.Id, Ordem = 2 },
        new Categoria { Id = categoriaB.Id, Ordem = 1 }
    };

            var primeiroResultado = await controller
                .AtualizarOrdemCategorias(primeiraOrdenacao);

            Assert.IsType<OkObjectResult>(primeiroResultado);

            context.ChangeTracker.Clear();

            Assert.Equal(2, (await context.Categorias
                .SingleAsync(c => c.Id == categoriaA.Id)).Ordem);

            Assert.Equal(1, (await context.Categorias
                .SingleAsync(c => c.Id == categoriaB.Id)).Ordem);

            var segundaOrdenacao = new List<Categoria>
    {
        new Categoria { Id = categoriaA.Id, Ordem = 1 },
        new Categoria { Id = categoriaB.Id, Ordem = 2 }
    };

            var segundoResultado = await controller
                .AtualizarOrdemCategorias(segundaOrdenacao);

            Assert.IsType<OkObjectResult>(segundoResultado);

            context.ChangeTracker.Clear();

            Assert.Equal(1, (await context.Categorias
                .SingleAsync(c => c.Id == categoriaA.Id)).Ordem);

            Assert.Equal(2, (await context.Categorias
                .SingleAsync(c => c.Id == categoriaB.Id)).Ordem);

            Assert.Equal(2, await context.Categorias.CountAsync());
        }


        [Fact]
        public async Task DeveRespeitarPoliticaDePropriedadeNaOrdenacao()
        {
            using var context = TestDbContextFactory.Create();

            var categoriaA = new Categoria
            {
                Nome = "Alimentacao",
                UsuarioId = "usuario-ficticio-001",
                MetaMensal = 500m,
                Ordem = 1
            };

            var categoriaB = new Categoria
            {
                Nome = "Transporte",
                UsuarioId = "usuario-ficticio-002",
                MetaMensal = 300m,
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

            var categorias = new List<Categoria>
    {
        new Categoria { Id = categoriaA.Id, Ordem = 3 }
    };

            var resultado = await controller
                .AtualizarOrdemCategorias(categorias);

            Assert.IsType<OkObjectResult>(resultado);

            context.ChangeTracker.Clear();

            var salvoA = await context.Categorias
                .AsNoTracking()
                .SingleAsync(c => c.Id == categoriaA.Id);

            var salvoB = await context.Categorias
                .AsNoTracking()
                .SingleAsync(c => c.Id == categoriaB.Id);

            Assert.Equal(3, salvoA.Ordem);
            Assert.Equal(2, salvoB.Ordem);

            Assert.Equal("usuario-ficticio-001", salvoA.UsuarioId);
            Assert.Equal("usuario-ficticio-002", salvoB.UsuarioId);

            Assert.Equal("Alimentacao", salvoA.Nome);
            Assert.Equal("Transporte", salvoB.Nome);

            Assert.Equal(500m, salvoA.MetaMensal);
            Assert.Equal(300m, salvoB.MetaMensal);

            Assert.Equal(2, await context.Categorias.CountAsync());
        }

        [Fact]
        public async Task DevePreservarOrdenacaoQuandoPoliticaDePropriedadeNaoAtendida()
        {
            using var context = TestDbContextFactory.Create();

            var categoriaA = new Categoria
            {
                Nome = "Alimentacao",
                UsuarioId = "usuario-ficticio-001",
                MetaMensal = 500m,
                Ordem = 1
            };

            var categoriaB = new Categoria
            {
                Nome = "Transporte",
                UsuarioId = "usuario-ficticio-002",
                MetaMensal = 300m,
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

            // Fixture local para regressão da política de propriedade.
            var lote = new List<Categoria>
    {
        new Categoria
        {
            Id = categoriaA.Id,
            Ordem = 2
        },
        new Categoria
        {
            Id = categoriaB.Id,
            Ordem = 1
        }
    };

            var resultado = await controller
                .AtualizarOrdemCategorias(lote);

            Assert.IsType<NotFoundObjectResult>(resultado);

            context.ChangeTracker.Clear();

            var salvoA = await context.Categorias
                .AsNoTracking()
                .SingleAsync(c => c.Id == categoriaA.Id);

            var salvoB = await context.Categorias
                .AsNoTracking()
                .SingleAsync(c => c.Id == categoriaB.Id);

            // Nenhuma alteração parcial deve ser persistida.
            Assert.Equal(1, salvoA.Ordem);
            Assert.Equal(2, salvoB.Ordem);

            Assert.Equal("usuario-ficticio-001", salvoA.UsuarioId);
            Assert.Equal("usuario-ficticio-002", salvoB.UsuarioId);

            Assert.Equal("Alimentacao", salvoA.Nome);
            Assert.Equal("Transporte", salvoB.Nome);

            Assert.Equal(500m, salvoA.MetaMensal);
            Assert.Equal(300m, salvoB.MetaMensal);

            Assert.Equal(2, await context.Categorias.CountAsync());
        }



    }
}
