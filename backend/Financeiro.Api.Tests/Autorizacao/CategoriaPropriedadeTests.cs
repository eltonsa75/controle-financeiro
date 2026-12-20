using System.Threading.Tasks;
using Financeiro.Api.Models;
using Financeiro.Api.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Xunit;
using System.Security.Claims;
using FinanceiroApi.Controllers;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Financeiro.Api.Tests.Autorizacao
{
    public class CategoriaPropriedadeTests
    {
        [Fact]
        public async Task DevePreservarCategoriaQuandoAutorizacaoNegada()
        {
            using var context = TestDbContextFactory.Create();

            var categoria = new Categoria
            {
                Nome = "Categoria Original",
                UsuarioId = "proprietario-ficticio",
                MetaMensal = 500m,
                CorHex = "#6366F1",
                Ordem = 1
            };

            context.Categorias.Add(categoria);
            await context.SaveChangesAsync();

            var idOriginal = categoria.Id;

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
                            "identidade-ficticia-sem-permissao")
                            },
                            "TesteLocal"))
                }
            };

            var model = new Categoria
            {
                Id = idOriginal,
                Nome = "Categoria de Teste",
                MetaMensal = 750m,
                Ordem = 2
            };

            var resultado = await controller.PutCategoria(
                idOriginal, model);

            Assert.IsType<NotFoundObjectResult>(resultado);

            context.ChangeTracker.Clear();

            var salvo = await context.Categorias
                .AsNoTracking()
                .SingleAsync();

            Assert.Equal(idOriginal, salvo.Id);
            Assert.Equal("proprietario-ficticio", salvo.UsuarioId);
            Assert.Equal("Categoria Original", salvo.Nome);
            Assert.Equal(500m, salvo.MetaMensal);
            Assert.Equal("#6366F1", salvo.CorHex);
            Assert.Equal(1, salvo.Ordem);
        }
    }
}
