using System.Threading.Tasks;
using Financeiro.Api.Models;
using Financeiro.Api.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Financeiro.Api.Tests.Persistencia
{
    public class CategoriaTests
    {
        [Fact]
        public async Task DeveSalvarCategoriaEmMemoria()
        {
            using var context = TestDbContextFactory.Create();

            var categoria = new Categoria
            {
                Nome = "Categoria Ficticia",
                UsuarioId = "usuario-teste-001",
                MetaMensal = 500.00m,
                CorHex = "#6366F1",
                Ordem = 1
            };

            context.Categorias.Add(categoria);
            await context.SaveChangesAsync();
            context.ChangeTracker.Clear();

            var resultado = await context.Categorias.AsNoTracking().SingleAsync();

            Assert.True(resultado.Id > 0);
            Assert.Equal("Categoria Ficticia", resultado.Nome);
            Assert.Equal("usuario-teste-001", resultado.UsuarioId);
            Assert.Equal(500.00m, resultado.MetaMensal);
            Assert.Equal(1, resultado.Ordem);
        }
    }
}
