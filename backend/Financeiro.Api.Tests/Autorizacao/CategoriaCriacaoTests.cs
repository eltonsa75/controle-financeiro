
using System.Security.Claims;
using System.Threading.Tasks;
using Financeiro.Api.Models;
using FinanceiroApi.Controllers;
using Financeiro.Api.Tests.Infrastructure;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using Xunit;

namespace Financeiro.Api.Tests.Autorizacao
{
    public class CategoriaCriacaoTests
    {
        [Fact]
        public async Task DeveCriarCategoriaDoProprioUsuario()
        {
            using var context = TestDbContextFactory.Create();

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

            var categoria = new Categoria
            {
                Nome = "Alimentacao",
                MetaMensal = 500m,
                CorHex = "#6366F1",
                PalavrasChave = "mercado, supermercado",
                Ordem = 1
            };

            Assert.Equal(
                0,
                await context.Categorias.CountAsync());

            var resultado = await controller
                .PostCategoria(categoria);

            var retorno = Assert.IsType<OkObjectResult>(
                resultado);

            var categoriaRetornada = Assert.IsType<Categoria>(
                retorno.Value);

            Assert.Equal(200, retorno.StatusCode);
            Assert.True(categoriaRetornada.Id > 0);

            Assert.Equal(
                "usuario-ficticio-001",
                categoriaRetornada.UsuarioId);

            var categoriaId = categoriaRetornada.Id;

            context.ChangeTracker.Clear();

            var categoriaSalva = await context.Categorias
                .AsNoTracking()
                .SingleAsync(c => c.Id == categoriaId);

            Assert.Equal(categoriaId, categoriaSalva.Id);
            Assert.Equal("Alimentacao", categoriaSalva.Nome);
            Assert.Equal(500m, categoriaSalva.MetaMensal);
            Assert.Equal("#6366F1", categoriaSalva.CorHex);

            Assert.Equal(
                "mercado, supermercado",
                categoriaSalva.PalavrasChave);

            Assert.Equal(1, categoriaSalva.Ordem);

            Assert.Equal(
                "usuario-ficticio-001",
                categoriaSalva.UsuarioId);

            Assert.Equal(
                1,
                await context.Categorias.CountAsync());
        }


        [Fact]
        public async Task DeveRejeitarCriacaoSemIdentidade()
        {
            using var context = TestDbContextFactory.Create();

            var categoriaExistente = new Categoria
            {
                Nome = "Transporte",
                UsuarioId = "usuario-ficticio-001",
                MetaMensal = 300m,
                CorHex = "#2563EB",
                PalavrasChave = "combustivel",
                Ordem = 1
            };

            context.Categorias.Add(categoriaExistente);
            await context.SaveChangesAsync();

            var categoriaId = categoriaExistente.Id;

            var controller = new CategoriasController(context);

            controller.ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(
                        new ClaimsIdentity())
                }
            };

            var novaCategoria = new Categoria
            {
                Nome = "Alimentacao",
                MetaMensal = 500m,
                CorHex = "#6366F1",
                PalavrasChave = "mercado",
                Ordem = 2
            };

            var resultado = await controller
                .PostCategoria(novaCategoria);

            var retorno = Assert.IsType<UnauthorizedObjectResult>(
                resultado);

            Assert.Equal(401, retorno.StatusCode);

            context.ChangeTracker.Clear();

            var categoriaPreservada = await context.Categorias
                .AsNoTracking()
                .SingleAsync(c => c.Id == categoriaId);

            Assert.Equal(categoriaId, categoriaPreservada.Id);
            Assert.Equal("Transporte", categoriaPreservada.Nome);

            Assert.Equal(
                "usuario-ficticio-001",
                categoriaPreservada.UsuarioId);

            Assert.Equal(300m, categoriaPreservada.MetaMensal);
            Assert.Equal("#2563EB", categoriaPreservada.CorHex);

            Assert.Equal(
                "combustivel",
                categoriaPreservada.PalavrasChave);

            Assert.Equal(1, categoriaPreservada.Ordem);

            Assert.False(await context.Categorias
                .AnyAsync(c => c.Nome == "Alimentacao"));

            Assert.Equal(
                1,
                await context.Categorias.CountAsync());
        }


        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        [InlineData("NOME_LONGO")]
        public async Task DeveRejeitarCriacaoComNomeInvalido(
            string? nome)
        {
            using var context = TestDbContextFactory.Create();

            var categoriaExistente = new Categoria
            {
                Nome = "Transporte",
                UsuarioId = "usuario-ficticio-001",
                MetaMensal = 300m,
                CorHex = "#2563EB",
                PalavrasChave = "combustivel",
                Ordem = 1
            };

            context.Categorias.Add(categoriaExistente);
            await context.SaveChangesAsync();

            var categoriaId = categoriaExistente.Id;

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

            var novaCategoria = new Categoria
            {
                Nome = nome == "NOME_LONGO"
                    ? new string('A', 101)
                    : nome!,
                UsuarioId = "usuario-ficticio-001",
                MetaMensal = 500m,
                CorHex = "#6366F1",
                PalavrasChave = "mercado",
                Ordem = 2
            };

            // Executa as validacoes da entidade.
            var resultadosValidacao = new List<ValidationResult>();

            var contextoValidacao = new ValidationContext(
                novaCategoria);

            var modeloValido = Validator.TryValidateObject(
                novaCategoria,
                contextoValidacao,
                resultadosValidacao,
                validateAllProperties: true);

            Assert.False(modeloValido);

            // Transfere os erros para o ModelState.
            foreach (var erro in resultadosValidacao)
            {
                foreach (var campo in erro.MemberNames)
                {
                    controller.ModelState.AddModelError(
                        campo,
                        erro.ErrorMessage ?? "Campo invalido.");
                }
            }

            Assert.False(controller.ModelState.IsValid);
            Assert.True(controller.ModelState.ContainsKey(
                nameof(Categoria.Nome)));

            var resultado = await controller
                .PostCategoria(novaCategoria);

            var retorno = Assert.IsType<BadRequestObjectResult>(
                resultado);

            Assert.Equal(400, retorno.StatusCode);

            context.ChangeTracker.Clear();

            var categoriaPreservada = await context.Categorias
                .AsNoTracking()
                .SingleAsync(c => c.Id == categoriaId);

            Assert.Equal(categoriaId, categoriaPreservada.Id);
            Assert.Equal("Transporte", categoriaPreservada.Nome);
            Assert.Equal(300m, categoriaPreservada.MetaMensal);
            Assert.Equal("#2563EB", categoriaPreservada.CorHex);
            Assert.Equal("combustivel",
                categoriaPreservada.PalavrasChave);

            Assert.Equal(1, categoriaPreservada.Ordem);

            Assert.Equal(
                "usuario-ficticio-001",
                categoriaPreservada.UsuarioId);

            Assert.Equal(
                1,
                await context.Categorias.CountAsync());
        }


        [Fact]
        public async Task DeveAtribuirProprietarioPeloContexto()
        {
            using var context = TestDbContextFactory.Create();

            const string usuarioId = "usuario-ficticio-001";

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

            var categoria = new Categoria
            {
                Nome = "Alimentacao",
                UsuarioId = string.Empty,
                MetaMensal = 500m,
                CorHex = "#6366F1",
                PalavrasChave = "mercado",
                Ordem = 1
            };

            var resultado = await controller
                .PostCategoria(categoria);

            var retorno = Assert.IsType<OkObjectResult>(
                resultado);

            var categoriaRetornada = Assert.IsType<Categoria>(
                retorno.Value);

            Assert.Equal(200, retorno.StatusCode);

            Assert.Equal(
                usuarioId,
                categoriaRetornada.UsuarioId);

            Assert.True(categoriaRetornada.Id > 0);

            var categoriaId = categoriaRetornada.Id;

            context.ChangeTracker.Clear();

            var categoriaSalva = await context.Categorias
                .AsNoTracking()
                .SingleAsync(c => c.Id == categoriaId);

            Assert.Equal(usuarioId, categoriaSalva.UsuarioId);
            Assert.Equal("Alimentacao", categoriaSalva.Nome);
            Assert.Equal(500m, categoriaSalva.MetaMensal);
            Assert.Equal("#6366F1", categoriaSalva.CorHex);
            Assert.Equal("mercado", categoriaSalva.PalavrasChave);
            Assert.Equal(1, categoriaSalva.Ordem);

            Assert.Equal(
                1,
                await context.Categorias.CountAsync());
        }



    }
}
