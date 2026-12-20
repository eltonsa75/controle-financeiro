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
    public class CategoriaPreservacaoTests
    {
        [Fact]
        public async Task DevePreservarProprietarioNaAtualizacao()
        {
            using var context = TestDbContextFactory.Create();
            var categoria = new Categoria
            {
                Nome = "Categoria Original",
                UsuarioId = "usuario-ficticio-001",
                MetaMensal = 500m,
                CorHex = "#6366F1",
                Ordem = 1
            };
            context.Categorias.Add(categoria);
            await context.SaveChangesAsync();
            var proprietarioOriginal = categoria.UsuarioId;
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
                Nome = "Categoria Atualizada",
                MetaMensal = 800m,
                CorHex = "#2563EB",
                Ordem = 2
            };
            var resultado = await controller.PutCategoria(idOriginal, model);
            Assert.IsType<OkObjectResult>(resultado);
            context.ChangeTracker.Clear();
            var salvo = await context.Categorias.SingleAsync();
            Assert.Equal(idOriginal, salvo.Id);
            Assert.Equal(proprietarioOriginal, salvo.UsuarioId);
            Assert.Equal("Categoria Atualizada", salvo.Nome);
            Assert.Equal(800m, salvo.MetaMensal);
            Assert.Equal("#2563EB", salvo.CorHex);
            Assert.Equal(2, salvo.Ordem);
        }
    }
}
