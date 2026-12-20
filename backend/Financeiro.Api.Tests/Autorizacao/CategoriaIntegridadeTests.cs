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
    public class CategoriaIntegridadeTests
    {
        [Fact]
        public async Task DevePreservarIntegridadeAposValidacaoRejeitada()
        {
            using var context = TestDbContextFactory.Create();
            var categoria = new Categoria
            {
                Nome = "Categoria Original",
                UsuarioId = "usuario-ficticio-001",
                MetaMensal = 500m,
                CorHex = "#6366F1",
                PalavrasChave = "alimentacao",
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
                    User = new ClaimsPrincipal(new ClaimsIdentity(new[]
                    {
                        new Claim(ClaimTypes.NameIdentifier, "usuario-ficticio-001")
                    }, "TesteLocal"))
                }
            };
            var model = new Categoria
            {
                Id = idOriginal,
                Nome = "   ",
                MetaMensal = 999m,
                CorHex = "#FFFFFF",
                PalavrasChave = "outro valor",
                Ordem = 99
            };
            var resultado = await controller.PutCategoria(idOriginal, model);
            Assert.IsType<BadRequestObjectResult>(resultado);
            context.ChangeTracker.Clear();
            var salvo = await context.Categorias.SingleAsync();
            Assert.Equal(idOriginal, salvo.Id);
            Assert.Equal("Categoria Original", salvo.Nome);
            Assert.Equal("usuario-ficticio-001", salvo.UsuarioId);
            Assert.Equal(500m, salvo.MetaMensal);
            Assert.Equal("#6366F1", salvo.CorHex);
            Assert.Equal("alimentacao", salvo.PalavrasChave);
            Assert.Equal(1, salvo.Ordem);
            Assert.Equal(1, await context.Categorias.CountAsync());
        }
    }
}
