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
    public class CategoriaInexistenteTests
    {
        [Fact]
        public async Task DeveRetornarNotFoundParaCategoriaInexistente()
        {
            using var context = TestDbContextFactory.Create();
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
                Id = 1,
                Nome = "Categoria Ficticia",
                MetaMensal = 500m,
                Ordem = 1
            };
            var resultado = await controller.PutCategoria(1, model);
            Assert.IsType<NotFoundObjectResult>(resultado);
            context.ChangeTracker.Clear();
            Assert.Empty(await context.Categorias.ToListAsync());
        }
    }
}
