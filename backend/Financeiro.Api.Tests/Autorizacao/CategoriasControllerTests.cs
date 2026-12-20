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
    public class CategoriasControllerTests
    {
        [Fact]
        public async Task DeveAtualizarCategoriaDoProprioUsuario()
        {
            using var context = TestDbContextFactory.Create();
            var categoria = new Categoria
            {
                Nome = "Categoria Original",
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
                    User = new ClaimsPrincipal(new ClaimsIdentity(new[]
                    {
                        new Claim(ClaimTypes.NameIdentifier, "usuario-ficticio-001")
                    }, "TesteLocal"))
                }
            };
            var model = new Categoria
            {
                Id = categoria.Id,
                Nome = "Categoria Atualizada",
                MetaMensal = 750m,
                Ordem = 2
            };
            var resultado = await controller.PutCategoria(categoria.Id, model);
            Assert.IsType<OkObjectResult>(resultado);
            context.ChangeTracker.Clear();
            var salvo = await context.Categorias.SingleAsync();
            Assert.Equal("Categoria Atualizada", salvo.Nome);
            Assert.Equal(750m, salvo.MetaMensal);
            Assert.Equal(2, salvo.Ordem);
            Assert.Equal("usuario-ficticio-001", salvo.UsuarioId);
        }
    }
}
