
using System;
using System.Security.Claims;
using System.Text.Json;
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
    public class CategoriaStatusTests
    {
        [Fact]
        public async Task DeveRetornarStatusDasCategorias()
        {
            using var context = TestDbContextFactory.Create();

            const string usuarioId = "usuario-ficticio-001";

            // Cria a categoria.
            var categoria = new Categoria
            {
                Nome = "Alimentacao",
                UsuarioId = usuarioId,
                MetaMensal = 500m,
                CorHex = "#6366F1",
                PalavrasChave = "mercado",
                Ordem = 1
            };

            context.Categorias.Add(categoria);

            await context.SaveChangesAsync();

            // Cria um lançamento fictício.
            var lancamento = new Lancamento
            {
                Descricao = "Compra supermercado",
                Valor = 150m,
                Tipo = "Despesa",
                Data = new DateTime(2026, 12, 10),
                DataEmissao = new DateTime(2026, 12, 10),
                CategoriaId = categoria.Id,
                UsuarioId = usuarioId
            };

            context.Lancamentos.Add(lancamento);

            await context.SaveChangesAsync();

            context.ChangeTracker.Clear();

            // Configura o contexto local do controller.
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

            // Consulta o status de dezembro de 2026.
            var resultado = await controller.GetStatus(
                12,
                2026,
                "mensal");

            var retorno = Assert.IsType<OkObjectResult>(
                resultado);

            Assert.Equal(200, retorno.StatusCode);

            Assert.NotNull(retorno.Value);

            // Converte o objeto anônimo retornado em JSON.
            var json = JsonSerializer.Serialize(retorno.Value);

            using var documento = JsonDocument.Parse(json);

            var registros = documento.RootElement;

            Assert.Equal(
                JsonValueKind.Array,
                registros.ValueKind);

            Assert.Equal(1, registros.GetArrayLength());

            var status = registros[0];

            // Valida os dados da categoria.
            Assert.Equal(
                categoria.Id,
                status.GetProperty("Id").GetInt32());

            Assert.Equal(
                "Alimentacao",
                status.GetProperty("Nome").GetString());

            Assert.Equal(
                1,
                status.GetProperty("Ordem").GetInt32());

            Assert.Equal(
                500m,
                status.GetProperty("MetaMensal").GetDecimal());

            Assert.Equal(
                "#6366F1",
                status.GetProperty("CorHex").GetString());

            Assert.Equal(
                "mercado",
                status.GetProperty("PalavrasChave").GetString());

            // Valida os indicadores financeiros.
            Assert.Equal(
                150m,
                status.GetProperty("GastoAtual").GetDecimal());

            Assert.Equal(
                30m,
                status.GetProperty("Percentual").GetDecimal());

            // Confirma a quantidade de registros.
            Assert.Equal(
                1,
                await context.Categorias.CountAsync());

            Assert.Equal(
                1,
                await context.Lancamentos.CountAsync());

            Assert.False(context.ChangeTracker.HasChanges());
        }


        [Fact]
        public async Task DeveRejeitarConsultaStatusSemIdentidade()
        {
            using var context = TestDbContextFactory.Create();

            // Prepara uma categoria fictícia.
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

            // Prepara um lançamento fictício.
            var lancamento = new Lancamento
            {
                Descricao = "Compra supermercado",
                Valor = 150m,
                Tipo = "Despesa",
                Data = new DateTime(2026, 12, 10),
                DataEmissao = new DateTime(2026, 12, 10),
                CategoriaId = categoriaId,
                UsuarioId = "usuario-ficticio-001"
            };

            context.Lancamentos.Add(lancamento);

            await context.SaveChangesAsync();

            var lancamentoId = lancamento.Id;

            context.ChangeTracker.Clear();

            // Contexto unitário sem identidade.
            var controller = new CategoriasController(context);

            controller.ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(
                        new ClaimsIdentity())
                }
            };

            // Executa o método diretamente em memória.
            var resultado = await controller.GetStatus(
                12,
                2026,
                "mensal");

            // Valida o retorno esperado.
            var retorno = Assert.IsType<UnauthorizedObjectResult>(
                resultado);

            Assert.Equal(401, retorno.StatusCode);

            Assert.Equal(
                "Usuário não identificado.",
                retorno.Value);

            // Confirma a preservação da categoria.
            var categoriaPreservada = await context.Categorias
                .AsNoTracking()
                .SingleAsync(c => c.Id == categoriaId);

            Assert.Equal(
                "Alimentacao",
                categoriaPreservada.Nome);

            Assert.Equal(
                500m,
                categoriaPreservada.MetaMensal);

            Assert.Equal(
                "usuario-ficticio-001",
                categoriaPreservada.UsuarioId);

            // Confirma a preservação do lançamento.
            var lancamentoPreservado = await context.Lancamentos
                .AsNoTracking()
                .SingleAsync(l => l.Id == lancamentoId);

            Assert.Equal(
                150m,
                lancamentoPreservado.Valor);

            Assert.Equal(
                categoriaId,
                lancamentoPreservado.CategoriaId);

            Assert.Equal(
                "usuario-ficticio-001",
                lancamentoPreservado.UsuarioId);

            // Confirma a integridade da persistência.
            Assert.Equal(
                1,
                await context.Categorias.CountAsync());

            Assert.Equal(
                1,
                await context.Lancamentos.CountAsync());

            Assert.False(context.ChangeTracker.HasChanges());

            Assert.Empty(context.ChangeTracker.Entries());
        }


        [Fact]
        public async Task DeveRetornarCategoriasSemLancamentos()
        {
            using var context = TestDbContextFactory.Create();

            const string usuarioId = "usuario-ficticio-001";

            // Cria categorias sem lançamentos financeiros.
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

            // Confirma que não existem lançamentos.
            Assert.Equal(
                0,
                await context.Lancamentos.CountAsync());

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

            // Executa a consulta do status.
            var resultado = await controller.GetStatus(
                12,
                2026,
                "mensal");

            var retorno = Assert.IsType<OkObjectResult>(
                resultado);

            Assert.Equal(200, retorno.StatusCode);

            Assert.NotNull(retorno.Value);

            // Converte o retorno em JSON.
            var json = JsonSerializer.Serialize(retorno.Value);

            using var documento = JsonDocument.Parse(json);

            var registros = documento.RootElement;

            Assert.Equal(
                JsonValueKind.Array,
                registros.ValueKind);

            Assert.Equal(2, registros.GetArrayLength());

            // Valida a primeira categoria.
            Assert.Equal(
                "Alimentacao",
                registros[0].GetProperty("Nome").GetString());

            Assert.Equal(
                500m,
                registros[0].GetProperty("MetaMensal").GetDecimal());

            // Valida a segunda categoria.
            Assert.Equal(
                "Transporte",
                registros[1].GetProperty("Nome").GetString());

            Assert.Equal(
                300m,
                registros[1].GetProperty("MetaMensal").GetDecimal());

            // Todas as categorias devem apresentar gasto zero.
            foreach (var status in registros.EnumerateArray())
            {
                Assert.Equal(
                    0m,
                    status.GetProperty("GastoAtual").GetDecimal());

                Assert.Equal(
                    0m,
                    status.GetProperty("Percentual").GetDecimal());
            }

            // Confirma a integridade dos registros.
            Assert.Equal(
                2,
                await context.Categorias.CountAsync());

            Assert.Equal(
                0,
                await context.Lancamentos.CountAsync());

            Assert.False(context.ChangeTracker.HasChanges());

            Assert.Empty(context.ChangeTracker.Entries());
        }


        [Fact]
        public async Task DeveRetornarStatusDasCategoriasDoProprioUsuario()
        {
            using var context = TestDbContextFactory.Create();

            const string usuarioId = "usuario-ficticio-001";

            var alimentacao = new Categoria
            {
                Nome = "Alimentacao",
                UsuarioId = usuarioId,
                MetaMensal = 500m,
                Ordem = 1
            };

            var transporte = new Categoria
            {
                Nome = "Transporte",
                UsuarioId = usuarioId,
                MetaMensal = 300m,
                Ordem = 2
            };

            context.Categorias.AddRange(
                alimentacao,
                transporte,
                new Categoria
                {
                    Nome = "Educacao",
                    UsuarioId = "usuario-ficticio-002",
                    MetaMensal = 800m,
                    Ordem = 3
                });

            await context.SaveChangesAsync();

            context.ChangeTracker.Clear();

            // Configura o contexto unitário.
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

            // Executa diretamente o método do controller.
            var resultado = await controller.GetStatus(
                12,
                2026,
                "mensal");

            var retorno = Assert.IsType<OkObjectResult>(
                resultado);

            Assert.Equal(200, retorno.StatusCode);

            Assert.NotNull(retorno.Value);

            var json = JsonSerializer.Serialize(retorno.Value);

            using var documento = JsonDocument.Parse(json);

            var registros = documento.RootElement;

            Assert.Equal(
                JsonValueKind.Array,
                registros.ValueKind);

            Assert.Equal(2, registros.GetArrayLength());

            // Valida as categorias esperadas.
            Assert.Equal(
                alimentacao.Id,
                registros[0].GetProperty("Id").GetInt32());

            Assert.Equal(
                transporte.Id,
                registros[1].GetProperty("Id").GetInt32());

            Assert.Equal(
                500m,
                registros[0].GetProperty("MetaMensal").GetDecimal());

            Assert.Equal(
                300m,
                registros[1].GetProperty("MetaMensal").GetDecimal());

            // Confirma que a persistência permanece intacta.
            Assert.Equal(
                3,
                await context.Categorias.CountAsync());

            Assert.Equal(
                0,
                await context.Lancamentos.CountAsync());

            Assert.False(context.ChangeTracker.HasChanges());

            Assert.Empty(context.ChangeTracker.Entries());
        }


        [Fact]
        public async Task DeveCalcularGastosConformeEscopoDosLancamentos()
        {
            using var context = TestDbContextFactory.Create();

            const string usuarioId = "usuario-ficticio-001";

            var alimentacao = new Categoria
            {
                Nome = "Alimentacao",
                UsuarioId = usuarioId,
                MetaMensal = 500m,
                Ordem = 1
            };

            var educacao = new Categoria
            {
                Nome = "Educacao",
                UsuarioId = "usuario-ficticio-002",
                MetaMensal = 1000m,
                Ordem = 2
            };

            context.Categorias.AddRange(
                alimentacao,
                educacao);

            await context.SaveChangesAsync();

            // Prepara lançamentos independentes.
            context.Lancamentos.AddRange(
                new Lancamento
                {
                    Descricao = "Compra supermercado",
                    Valor = 150m,
                    Tipo = "Despesa",
                    Data = new DateTime(2026, 12, 10),
                    DataEmissao = new DateTime(2026, 12, 10),
                    CategoriaId = alimentacao.Id,
                    UsuarioId = usuarioId
                },
                new Lancamento
                {
                    Descricao = "Material escolar",
                    Valor = 900m,
                    Tipo = "Despesa",
                    Data = new DateTime(2026, 12, 10),
                    DataEmissao = new DateTime(2026, 12, 10),
                    CategoriaId = educacao.Id,
                    UsuarioId = "usuario-ficticio-002"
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
                            usuarioId)
                            },
                            "TesteLocal"))
                }
            };

            var resultado = await controller.GetStatus(
                12,
                2026,
                "mensal");

            var retorno = Assert.IsType<OkObjectResult>(
                resultado);

            Assert.Equal(200, retorno.StatusCode);

            Assert.NotNull(retorno.Value);

            var json = JsonSerializer.Serialize(retorno.Value);

            using var documento = JsonDocument.Parse(json);

            var registros = documento.RootElement;

            Assert.Equal(
                JsonValueKind.Array,
                registros.ValueKind);

            Assert.Equal(1, registros.GetArrayLength());

            var status = registros[0];

            // Valida a categoria retornada.
            Assert.Equal(
                alimentacao.Id,
                status.GetProperty("Id").GetInt32());

            Assert.Equal(
                "Alimentacao",
                status.GetProperty("Nome").GetString());

            // Valida os indicadores financeiros.
            Assert.Equal(
                500m,
                status.GetProperty("MetaMensal").GetDecimal());

            Assert.Equal(
                150m,
                status.GetProperty("GastoAtual").GetDecimal());

            Assert.Equal(
                30m,
                status.GetProperty("Percentual").GetDecimal());

            // Confirma a integridade dos registros.
            Assert.Equal(
                2,
                await context.Categorias.CountAsync());

            Assert.Equal(
                2,
                await context.Lancamentos.CountAsync());

            Assert.False(context.ChangeTracker.HasChanges());

            Assert.Empty(context.ChangeTracker.Entries());
        }


        [Fact]
        public async Task DeveSepararGastosPorCategoria()
        {
            using var context = TestDbContextFactory.Create();

            const string usuarioId = "usuario-ficticio-001";

            var alimentacao = new Categoria
            {
                Nome = "Alimentacao",
                UsuarioId = usuarioId,
                MetaMensal = 500m,
                Ordem = 1
            };

            var transporte = new Categoria
            {
                Nome = "Transporte",
                UsuarioId = usuarioId,
                MetaMensal = 400m,
                Ordem = 2
            };

            context.Categorias.AddRange(
                alimentacao,
                transporte);

            await context.SaveChangesAsync();

            var data = new DateTime(2026, 12, 10);

            context.Lancamentos.AddRange(
                new Lancamento
                {
                    Descricao = "Supermercado",
                    Valor = 150m,
                    Tipo = "Despesa",
                    Data = data,
                    DataEmissao = data,
                    CategoriaId = alimentacao.Id,
                    UsuarioId = usuarioId
                },
                new Lancamento
                {
                    Descricao = "Combustivel",
                    Valor = 100m,
                    Tipo = "Despesa",
                    Data = data,
                    DataEmissao = data,
                    CategoriaId = transporte.Id,
                    UsuarioId = usuarioId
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
                            usuarioId)
                            },
                            "TesteLocal"))
                }
            };

            var resultado = await controller.GetStatus(
                12,
                2026,
                "mensal");

            var retorno = Assert.IsType<OkObjectResult>(
                resultado);

            Assert.Equal(200, retorno.StatusCode);

            var json = JsonSerializer.Serialize(retorno.Value);

            using var documento = JsonDocument.Parse(json);

            var registros = documento.RootElement;

            Assert.Equal(
                JsonValueKind.Array,
                registros.ValueKind);

            Assert.Equal(2, registros.GetArrayLength());

            // Valida Alimentacao.
            var statusAlimentacao = registros[0];

            Assert.Equal(
                alimentacao.Id,
                statusAlimentacao.GetProperty("Id").GetInt32());

            Assert.Equal(
                150m,
                statusAlimentacao.GetProperty("GastoAtual").GetDecimal());

            Assert.Equal(
                30m,
                statusAlimentacao.GetProperty("Percentual").GetDecimal());

            // Valida Transporte.
            var statusTransporte = registros[1];

            Assert.Equal(
                transporte.Id,
                statusTransporte.GetProperty("Id").GetInt32());

            Assert.Equal(
                100m,
                statusTransporte.GetProperty("GastoAtual").GetDecimal());

            Assert.Equal(
                25m,
                statusTransporte.GetProperty("Percentual").GetDecimal());

            // Confirma a integridade dos registros.
            Assert.Equal(
                2,
                await context.Categorias.CountAsync());

            Assert.Equal(
                2,
                await context.Lancamentos.CountAsync());

            Assert.False(context.ChangeTracker.HasChanges());

            Assert.Empty(context.ChangeTracker.Entries());
        }


        [Fact]
        public async Task DeveFiltrarLancamentosPorMesEAno()
        {
            using var context = TestDbContextFactory.Create();

            const string usuarioId = "usuario-ficticio-001";

            var categoria = new Categoria
            {
                Nome = "Alimentacao",
                UsuarioId = usuarioId,
                MetaMensal = 500m,
                Ordem = 1
            };

            context.Categorias.Add(categoria);

            await context.SaveChangesAsync();

            // Cria lançamentos em períodos diferentes.
            context.Lancamentos.AddRange(
                new Lancamento
                {
                    Descricao = "Supermercado",
                    Valor = 150m,
                    Tipo = "Despesa",
                    Data = new DateTime(2026, 12, 10),
                    DataEmissao = new DateTime(2026, 12, 10),
                    CategoriaId = categoria.Id,
                    UsuarioId = usuarioId
                },
                new Lancamento
                {
                    Descricao = "Padaria",
                    Valor = 50m,
                    Tipo = "Despesa",
                    Data = new DateTime(2026, 12, 15),
                    DataEmissao = new DateTime(2026, 12, 15),
                    CategoriaId = categoria.Id,
                    UsuarioId = usuarioId
                },
                new Lancamento
                {
                    Descricao = "Compra anterior",
                    Valor = 300m,
                    Tipo = "Despesa",
                    Data = new DateTime(2026, 11, 10),
                    DataEmissao = new DateTime(2026, 11, 10),
                    CategoriaId = categoria.Id,
                    UsuarioId = usuarioId
                },
                new Lancamento
                {
                    Descricao = "Compra ano anterior",
                    Valor = 400m,
                    Tipo = "Despesa",
                    Data = new DateTime(2025, 12, 10),
                    DataEmissao = new DateTime(2025, 12, 10),
                    CategoriaId = categoria.Id,
                    UsuarioId = usuarioId
                },
                new Lancamento
                {
                    Descricao = "Compra futura",
                    Valor = 250m,
                    Tipo = "Despesa",
                    Data = new DateTime(2027, 1, 10),
                    DataEmissao = new DateTime(2027, 1, 10),
                    CategoriaId = categoria.Id,
                    UsuarioId = usuarioId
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
                            usuarioId)
                            },
                            "TesteLocal"))
                }
            };

            // Consulta dezembro de 2026.
            var resultado = await controller.GetStatus(
                12,
                2026,
                "mensal");

            var retorno = Assert.IsType<OkObjectResult>(
                resultado);

            Assert.Equal(200, retorno.StatusCode);

            Assert.NotNull(retorno.Value);

            var json = JsonSerializer.Serialize(retorno.Value);

            using var documento = JsonDocument.Parse(json);

            var registros = documento.RootElement;

            Assert.Equal(
                JsonValueKind.Array,
                registros.ValueKind);

            Assert.Equal(1, registros.GetArrayLength());

            var status = registros[0];

            Assert.Equal(
                categoria.Id,
                status.GetProperty("Id").GetInt32());

            Assert.Equal(
                500m,
                status.GetProperty("MetaMensal").GetDecimal());

            // Apenas dezembro de 2026.
            Assert.Equal(
                200m,
                status.GetProperty("GastoAtual").GetDecimal());

            Assert.Equal(
                40m,
                status.GetProperty("Percentual").GetDecimal());

            // Confirma que nenhum lançamento foi removido.
            Assert.Equal(
                5,
                await context.Lancamentos.CountAsync());

            Assert.Equal(
                1150m,
                await context.Lancamentos.SumAsync(l => l.Valor));

            Assert.Equal(
                1,
                await context.Categorias.CountAsync());

            Assert.False(context.ChangeTracker.HasChanges());

            Assert.Empty(context.ChangeTracker.Entries());
        }


        [Fact]
        public async Task DeveCalcularGastosComValoresAbsolutos()
        {
            using var context = TestDbContextFactory.Create();

            const string usuarioId = "usuario-ficticio-001";

            var categoria = new Categoria
            {
                Nome = "Alimentacao",
                UsuarioId = usuarioId,
                MetaMensal = 500m,
                Ordem = 1
            };

            context.Categorias.Add(categoria);

            await context.SaveChangesAsync();

            var data = new DateTime(2026, 12, 10);

            // Cria lançamentos com diferentes valores.
            context.Lancamentos.AddRange(
                new Lancamento
                {
                    Descricao = "Supermercado",
                    Valor = 150.75m,
                    Tipo = "Despesa",
                    Data = data,
                    DataEmissao = data,
                    CategoriaId = categoria.Id,
                    UsuarioId = usuarioId
                },
                new Lancamento
                {
                    Descricao = "Padaria",
                    Valor = -49.25m,
                    Tipo = "Despesa",
                    Data = data,
                    DataEmissao = data,
                    CategoriaId = categoria.Id,
                    UsuarioId = usuarioId
                },
                new Lancamento
                {
                    Descricao = "Restaurante",
                    Valor = 100.50m,
                    Tipo = "Despesa",
                    Data = data,
                    DataEmissao = data,
                    CategoriaId = categoria.Id,
                    UsuarioId = usuarioId
                },
                new Lancamento
                {
                    Descricao = "Lanchonete",
                    Valor = -24.50m,
                    Tipo = "Despesa",
                    Data = data,
                    DataEmissao = data,
                    CategoriaId = categoria.Id,
                    UsuarioId = usuarioId
                },
                new Lancamento
                {
                    Descricao = "Registro zerado",
                    Valor = 0m,
                    Tipo = "Despesa",
                    Data = data,
                    DataEmissao = data,
                    CategoriaId = categoria.Id,
                    UsuarioId = usuarioId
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
                            usuarioId)
                            },
                            "TesteLocal"))
                }
            };

            // Executa a consulta.
            var resultado = await controller.GetStatus(
                12,
                2026,
                "mensal");

            var retorno = Assert.IsType<OkObjectResult>(
                resultado);

            Assert.Equal(200, retorno.StatusCode);

            Assert.NotNull(retorno.Value);

            var json = JsonSerializer.Serialize(retorno.Value);

            using var documento = JsonDocument.Parse(json);

            var registros = documento.RootElement;

            Assert.Equal(
                JsonValueKind.Array,
                registros.ValueKind);

            Assert.Equal(1, registros.GetArrayLength());

            var status = registros[0];

            // Valida a categoria.
            Assert.Equal(
                categoria.Id,
                status.GetProperty("Id").GetInt32());

            Assert.Equal(
                500m,
                status.GetProperty("MetaMensal").GetDecimal());

            // Valida a soma dos valores absolutos.
            Assert.Equal(
                325m,
                status.GetProperty("GastoAtual").GetDecimal());

            // Valida o percentual da meta.
            Assert.Equal(
                65m,
                status.GetProperty("Percentual").GetDecimal());

            // Confirma que os valores originais foram preservados.
            Assert.Equal(
                177.50m,
                await context.Lancamentos.SumAsync(l => l.Valor));

            Assert.Equal(
                2,
                await context.Lancamentos.CountAsync(
                    l => l.Valor < 0));

            Assert.Equal(
                2,
                await context.Lancamentos.CountAsync(
                    l => l.Valor > 0));

            Assert.Equal(
                1,
                await context.Lancamentos.CountAsync(
                    l => l.Valor == 0));

            Assert.Equal(
                5,
                await context.Lancamentos.CountAsync());

            Assert.Equal(
                1,
                await context.Categorias.CountAsync());

            Assert.False(context.ChangeTracker.HasChanges());

            Assert.Empty(context.ChangeTracker.Entries());
        }


        [Theory]
        [InlineData(500, 125, 25)]
        [InlineData(400, 200, 50)]
        [InlineData(300, 225, 75)]
        [InlineData(1000, 1000, 100)]
        [InlineData(500, 750, 150)]
        [InlineData(300, 99.90, 33.30)]
        public async Task DeveCalcularPercentualDaMeta(
            decimal metaMensal,
            decimal gastoAtual,
            decimal percentualEsperado)
        {
            using var context = TestDbContextFactory.Create();

            const string usuarioId = "usuario-ficticio-001";

            var categoria = new Categoria
            {
                Nome = "Categoria Teste Percentual",
                UsuarioId = usuarioId,
                MetaMensal = metaMensal,
                Ordem = 1
            };

            context.Categorias.Add(categoria);

            await context.SaveChangesAsync();

            var data = new DateTime(2026, 12, 10);

            var lancamento = new Lancamento
            {
                Descricao = "Lancamento teste percentual",
                Valor = gastoAtual,
                Tipo = "Despesa",
                Data = data,
                DataEmissao = data,
                CategoriaId = categoria.Id,
                UsuarioId = usuarioId
            };

            context.Lancamentos.Add(lancamento);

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
            var resultado = await controller.GetStatus(
                12,
                2026,
                "mensal");

            var retorno = Assert.IsType<OkObjectResult>(
                resultado);

            Assert.Equal(200, retorno.StatusCode);

            Assert.NotNull(retorno.Value);

            var json = JsonSerializer.Serialize(retorno.Value);

            using var documento = JsonDocument.Parse(json);

            var registros = documento.RootElement;

            Assert.Equal(
                JsonValueKind.Array,
                registros.ValueKind);

            Assert.Equal(1, registros.GetArrayLength());

            var status = registros[0];

            // Valida a categoria.
            Assert.Equal(
                categoria.Id,
                status.GetProperty("Id").GetInt32());

            // Valida a meta mensal.
            Assert.Equal(
                metaMensal,
                status.GetProperty("MetaMensal").GetDecimal());

            // Valida o gasto atual.
            Assert.Equal(
                gastoAtual,
                status.GetProperty("GastoAtual").GetDecimal());

            // Valida o percentual calculado.
            Assert.Equal(
                percentualEsperado,
                status.GetProperty("Percentual").GetDecimal());

            // Confirma a integridade dos registros.
            Assert.Equal(
                1,
                await context.Categorias.CountAsync());

            Assert.Equal(
                1,
                await context.Lancamentos.CountAsync());

            Assert.Equal(
                gastoAtual,
                await context.Lancamentos.SumAsync(l => l.Valor));

            Assert.False(context.ChangeTracker.HasChanges());

            Assert.Empty(context.ChangeTracker.Entries());
        }


        [Theory]
        [InlineData(0)]
        [InlineData(150)]
        [InlineData(1500)]
        public async Task DeveRetornarPercentualZeroQuandoMetaForZero(
            decimal gastoAtual)
        {
            using var context = TestDbContextFactory.Create();

            const string usuarioId = "usuario-ficticio-001";

            // Cria categoria sem meta mensal.
            var categoria = new Categoria
            {
                Nome = "Categoria Sem Meta",
                UsuarioId = usuarioId,
                MetaMensal = 0m,
                Ordem = 1
            };

            context.Categorias.Add(categoria);

            await context.SaveChangesAsync();

            var data = new DateTime(2026, 12, 10);

            // Cria lançamento financeiro.
            var lancamento = new Lancamento
            {
                Descricao = "Lancamento sem meta mensal",
                Valor = gastoAtual,
                Tipo = "Despesa",
                Data = data,
                DataEmissao = data,
                CategoriaId = categoria.Id,
                UsuarioId = usuarioId
            };

            context.Lancamentos.Add(lancamento);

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
            var resultado = await controller.GetStatus(
                12,
                2026,
                "mensal");

            // Confirma que não ocorreu erro interno.
            var retorno = Assert.IsType<OkObjectResult>(
                resultado);

            Assert.Equal(200, retorno.StatusCode);

            Assert.NotNull(retorno.Value);

            var json = JsonSerializer.Serialize(retorno.Value);

            using var documento = JsonDocument.Parse(json);

            var registros = documento.RootElement;

            Assert.Equal(
                JsonValueKind.Array,
                registros.ValueKind);

            Assert.Equal(1, registros.GetArrayLength());

            var status = registros[0];

            // Valida a categoria.
            Assert.Equal(
                categoria.Id,
                status.GetProperty("Id").GetInt32());

            // Confirma que a meta permanece zero.
            Assert.Equal(
                0m,
                status.GetProperty("MetaMensal").GetDecimal());

            // O gasto deve ser retornado normalmente.
            Assert.Equal(
                gastoAtual,
                status.GetProperty("GastoAtual").GetDecimal());

            // O percentual deve ser zero.
            Assert.Equal(
                0m,
                status.GetProperty("Percentual").GetDecimal());

            // Confirma a integridade dos registros.
            Assert.Equal(
                1,
                await context.Categorias.CountAsync());

            Assert.Equal(
                1,
                await context.Lancamentos.CountAsync());

            Assert.Equal(
                gastoAtual,
                await context.Lancamentos.SumAsync(l => l.Valor));

            var categoriaPreservada = await context.Categorias
                .AsNoTracking()
                .SingleAsync(c => c.Id == categoria.Id);

            Assert.Equal(
                0m,
                categoriaPreservada.MetaMensal);

            Assert.False(context.ChangeTracker.HasChanges());

            Assert.Empty(context.ChangeTracker.Entries());
        }


        [Fact]
        public async Task DeveRetornarStatusOrdenadoPorOrdemENome()
        {
            using var context = TestDbContextFactory.Create();

            const string usuarioId = "usuario-ficticio-001";

            // Categorias cadastradas fora da ordem esperada.
            var categorias = new[]
            {
        new Categoria
        {
            Nome = "Transporte",
            UsuarioId = usuarioId,
            MetaMensal = 300m,
            Ordem = 3
        },
        new Categoria
        {
            Nome = "Saude",
            UsuarioId = usuarioId,
            MetaMensal = 400m,
            Ordem = 2
        },
        new Categoria
        {
            Nome = "Moradia",
            UsuarioId = usuarioId,
            MetaMensal = 1000m,
            Ordem = 1
        },
        new Categoria
        {
            Nome = "Educacao",
            UsuarioId = usuarioId,
            MetaMensal = 800m,
            Ordem = 2
        },
        new Categoria
        {
            Nome = "Alimentacao",
            UsuarioId = usuarioId,
            MetaMensal = 500m,
            Ordem = 1
        }
    };

            context.Categorias.AddRange(categorias);

            await context.SaveChangesAsync();

            var data = new DateTime(2026, 12, 10);

            var valores = new[]
            {
        150m,
        100m,
        800m,
        200m,
        150m
    };

            // Cria um lançamento para cada categoria.
            for (int i = 0; i < categorias.Length; i++)
            {
                context.Lancamentos.Add(new Lancamento
                {
                    Descricao = $"Despesa {categorias[i].Nome}",
                    Valor = valores[i],
                    Tipo = "Despesa",
                    Data = data,
                    DataEmissao = data,
                    CategoriaId = categorias[i].Id,
                    UsuarioId = usuarioId
                });
            }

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
            var resultado = await controller.GetStatus(
                12,
                2026,
                "mensal");

            var retorno = Assert.IsType<OkObjectResult>(
                resultado);

            Assert.Equal(200, retorno.StatusCode);

            Assert.NotNull(retorno.Value);

            var json = JsonSerializer.Serialize(retorno.Value);

            using var documento = JsonDocument.Parse(json);

            var registros = documento.RootElement;

            Assert.Equal(
                JsonValueKind.Array,
                registros.ValueKind);

            Assert.Equal(5, registros.GetArrayLength());

            // Define a sequência esperada.
            var nomesEsperados = new[]
            {
        "Alimentacao",
        "Moradia",
        "Educacao",
        "Saude",
        "Transporte"
    };

            var ordensEsperadas = new[]
            {
        1, 1, 2, 2, 3
    };

            var metasEsperadas = new[]
            {
        500m, 1000m, 800m, 400m, 300m
    };

            var gastosEsperados = new[]
            {
        150m, 800m, 200m, 100m, 150m
    };

            var percentuaisEsperados = new[]
            {
        30m, 80m, 25m, 25m, 50m
    };

            var idsEsperados = new[]
            {
        categorias[4].Id,
        categorias[2].Id,
        categorias[3].Id,
        categorias[1].Id,
        categorias[0].Id
    };

            // Valida a ordenação e os indicadores.
            for (int i = 0; i < registros.GetArrayLength(); i++)
            {
                var status = registros[i];

                Assert.Equal(
                    idsEsperados[i],
                    status.GetProperty("Id").GetInt32());

                Assert.Equal(
                    nomesEsperados[i],
                    status.GetProperty("Nome").GetString());

                Assert.Equal(
                    ordensEsperadas[i],
                    status.GetProperty("Ordem").GetInt32());

                Assert.Equal(
                    metasEsperadas[i],
                    status.GetProperty("MetaMensal").GetDecimal());

                Assert.Equal(
                    gastosEsperados[i],
                    status.GetProperty("GastoAtual").GetDecimal());

                Assert.Equal(
                    percentuaisEsperados[i],
                    status.GetProperty("Percentual").GetDecimal());
            }

            // Confirma a integridade dos registros.
            Assert.Equal(
                5,
                await context.Categorias.CountAsync());

            Assert.Equal(
                5,
                await context.Lancamentos.CountAsync());

            Assert.Equal(
                1400m,
                await context.Lancamentos.SumAsync(l => l.Valor));

            Assert.False(context.ChangeTracker.HasChanges());

            Assert.Empty(context.ChangeTracker.Entries());
        }


        [Fact]
        public async Task DevePreservarIntegridadeDosDadosDuranteConsultaStatus()
        {
            using var context = TestDbContextFactory.Create();

            const string usuarioId = "usuario-ficticio-001";

            var alimentacao = new Categoria
            {
                Nome = "Alimentacao",
                UsuarioId = usuarioId,
                MetaMensal = 500m,
                CorHex = "#6366F1",
                PalavrasChave = "mercado, padaria",
                Ordem = 1
            };

            var transporte = new Categoria
            {
                Nome = "Transporte",
                UsuarioId = usuarioId,
                MetaMensal = 400m,
                CorHex = "#2563EB",
                PalavrasChave = "combustivel",
                Ordem = 2
            };

            context.Categorias.AddRange(
                alimentacao,
                transporte);

            await context.SaveChangesAsync();

            var data = new DateTime(2026, 12, 10);

            context.Lancamentos.AddRange(
                new Lancamento
                {
                    Descricao = "Supermercado",
                    Valor = 150m,
                    Tipo = "Despesa",
                    Data = data,
                    DataEmissao = data,
                    CategoriaId = alimentacao.Id,
                    UsuarioId = usuarioId
                },
                new Lancamento
                {
                    Descricao = "Padaria",
                    Valor = 50m,
                    Tipo = "Despesa",
                    Data = data,
                    DataEmissao = data,
                    CategoriaId = alimentacao.Id,
                    UsuarioId = usuarioId
                },
                new Lancamento
                {
                    Descricao = "Combustivel",
                    Valor = 100m,
                    Tipo = "Despesa",
                    Data = data,
                    DataEmissao = data,
                    CategoriaId = transporte.Id,
                    UsuarioId = usuarioId
                });

            await context.SaveChangesAsync();

            context.ChangeTracker.Clear();

            // Captura o estado inicial das categorias.
            var categoriasAntes = await context.Categorias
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
                .ToArrayAsync();

            // Captura o estado inicial dos lançamentos.
            var lancamentosAntes = await context.Lancamentos
                .AsNoTracking()
                .OrderBy(l => l.Id)
                .Select(l => new
                {
                    l.Id,
                    l.Descricao,
                    l.UsuarioId,
                    l.CategoriaId,
                    l.Valor,
                    l.Tipo,
                    l.Data,
                    l.DataEmissao,
                    l.DataImportacao,
                    l.CnpjEmitente,
                    l.Subtotal,
                    l.Desconto
                })
                .ToArrayAsync();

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

            string? respostaAnterior = null;

            // Executa três consultas consecutivas.
            for (int i = 0; i < 3; i++)
            {
                var resultado = await controller.GetStatus(
                    12,
                    2026,
                    "mensal");

                var retorno = Assert.IsType<OkObjectResult>(
                    resultado);

                Assert.Equal(200, retorno.StatusCode);

                Assert.NotNull(retorno.Value);

                var json = JsonSerializer.Serialize(retorno.Value);

                using var documento = JsonDocument.Parse(json);

                var registros = documento.RootElement;

                Assert.Equal(
                    JsonValueKind.Array,
                    registros.ValueKind);

                Assert.Equal(2, registros.GetArrayLength());

                // Valida Alimentacao.
                Assert.Equal(
                    alimentacao.Id,
                    registros[0].GetProperty("Id").GetInt32());

                Assert.Equal(
                    200m,
                    registros[0].GetProperty("GastoAtual").GetDecimal());

                Assert.Equal(
                    40m,
                    registros[0].GetProperty("Percentual").GetDecimal());

                // Valida Transporte.
                Assert.Equal(
                    transporte.Id,
                    registros[1].GetProperty("Id").GetInt32());

                Assert.Equal(
                    100m,
                    registros[1].GetProperty("GastoAtual").GetDecimal());

                Assert.Equal(
                    25m,
                    registros[1].GetProperty("Percentual").GetDecimal());

                // Confirma consistência entre as respostas.
                if (respostaAnterior != null)
                {
                    Assert.Equal(respostaAnterior, json);
                }

                respostaAnterior = json;

                Assert.False(context.ChangeTracker.HasChanges());

                Assert.Empty(context.ChangeTracker.Entries());
            }

            // Captura o estado final das categorias.
            var categoriasDepois = await context.Categorias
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
                .ToArrayAsync();

            // Captura o estado final dos lançamentos.
            var lancamentosDepois = await context.Lancamentos
                .AsNoTracking()
                .OrderBy(l => l.Id)
                .Select(l => new
                {
                    l.Id,
                    l.Descricao,
                    l.UsuarioId,
                    l.CategoriaId,
                    l.Valor,
                    l.Tipo,
                    l.Data,
                    l.DataEmissao,
                    l.DataImportacao,
                    l.CnpjEmitente,
                    l.Subtotal,
                    l.Desconto
                })
                .ToArrayAsync();

            // Compara os estados inicial e final.
            Assert.Equal(categoriasAntes, categoriasDepois);

            Assert.Equal(lancamentosAntes, lancamentosDepois);

            // Confirma as quantidades originais.
            Assert.Equal(
                2,
                await context.Categorias.CountAsync());

            Assert.Equal(
                3,
                await context.Lancamentos.CountAsync());

            // Confirma o total financeiro original.
            Assert.Equal(
                300m,
                await context.Lancamentos.SumAsync(l => l.Valor));

            Assert.False(context.ChangeTracker.HasChanges());

            Assert.Empty(context.ChangeTracker.Entries());
        }

        [Fact]
        public async Task DevePreservarConsistenciaDaPropriedadeDosLancamentos()
        {
            using var context = TestDbContextFactory.Create();

            const string usuarioId = "usuario-ficticio-001";

            var categoria = new Categoria
            {
                Nome = "Alimentacao",
                UsuarioId = usuarioId,
                MetaMensal = 500m,
                Ordem = 1
            };

            context.Categorias.Add(categoria);

            await context.SaveChangesAsync();

            var data = new DateTime(2026, 12, 10);

            context.Lancamentos.AddRange(
                new Lancamento
                {
                    Descricao = "Supermercado",
                    Valor = 150m,
                    Tipo = "Despesa",
                    Data = data,
                    DataEmissao = data,
                    CategoriaId = categoria.Id,
                    UsuarioId = usuarioId
                },
                new Lancamento
                {
                    Descricao = "Padaria",
                    Valor = 50m,
                    Tipo = "Despesa",
                    Data = data,
                    DataEmissao = data,
                    CategoriaId = categoria.Id,
                    UsuarioId = usuarioId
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
                            usuarioId)
                            },
                            "TesteLocal"))
                }
            };

            var resultado = await controller.GetStatus(
                12,
                2026,
                "mensal");

            var retorno = Assert.IsType<OkObjectResult>(
                resultado);

            Assert.Equal(200, retorno.StatusCode);

            Assert.NotNull(retorno.Value);

            var json = JsonSerializer.Serialize(retorno.Value);

            using var documento = JsonDocument.Parse(json);

            var registros = documento.RootElement;

            Assert.Equal(1, registros.GetArrayLength());

            var status = registros[0];

            Assert.Equal(
                categoria.Id,
                status.GetProperty("Id").GetInt32());

            Assert.Equal(
                200m,
                status.GetProperty("GastoAtual").GetDecimal());

            Assert.Equal(
                40m,
                status.GetProperty("Percentual").GetDecimal());

            var lancamentos = await context.Lancamentos
                .AsNoTracking()
                .ToListAsync();

            Assert.Equal(2, lancamentos.Count);

            Assert.All(lancamentos, lancamento =>
            {
                Assert.Equal(usuarioId, lancamento.UsuarioId);

                Assert.Equal(
                    categoria.Id,
                    lancamento.CategoriaId);
            });

            Assert.Equal(
                1,
                await context.Categorias.CountAsync());

            Assert.False(context.ChangeTracker.HasChanges());

            Assert.Empty(context.ChangeTracker.Entries());
        }

        [Fact]
        public async Task DeveDesconsiderarLancamentosComPropriedadeInconsistente()
        {
            using var context = TestDbContextFactory.Create();

            const string usuarioId = "usuario-ficticio-001";

            var categoria = new Categoria
            {
                Nome = "Alimentacao",
                UsuarioId = usuarioId,
                MetaMensal = 500m,
                Ordem = 1
            };

            context.Categorias.Add(categoria);
            await context.SaveChangesAsync();

            var data = new DateTime(2026, 12, 10);

            // Registro válido.
            context.Lancamentos.Add(new Lancamento
            {
                Descricao = "Supermercado",
                Valor = 150m,
                Tipo = "Despesa",
                Data = data,
                DataEmissao = data,
                CategoriaId = categoria.Id,
                UsuarioId = usuarioId
            });

            // Registro histórico fictício com propriedade inconsistente.
            context.Lancamentos.Add(new Lancamento
            {
                Descricao = "Registro inconsistente",
                Valor = 200m,
                Tipo = "Despesa",
                Data = data,
                DataEmissao = data,
                CategoriaId = categoria.Id,
                UsuarioId = "usuario-ficticio-002"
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
                            usuarioId)
                            },
                            "TesteLocal"))
                }
            };

            var resultado = await controller.GetStatus(
                12, 2026, "mensal");

            var retorno = Assert.IsType<OkObjectResult>(
                resultado);

            Assert.Equal(200, retorno.StatusCode);
            Assert.NotNull(retorno.Value);

            var json = JsonSerializer.Serialize(retorno.Value);

            using var documento = JsonDocument.Parse(json);

            var registros = documento.RootElement;

            Assert.Equal(JsonValueKind.Array, registros.ValueKind);
            Assert.Equal(1, registros.GetArrayLength());

            var status = registros[0];

            Assert.Equal(
                categoria.Id,
                status.GetProperty("Id").GetInt32());

            Assert.Equal(
                500m,
                status.GetProperty("MetaMensal").GetDecimal());

            Assert.Equal(
                150m,
                status.GetProperty("GastoAtual").GetDecimal());

            Assert.Equal(
                30m,
                status.GetProperty("Percentual").GetDecimal());

            // Confirma a preservação dos registros originais.
            Assert.Equal(
                2,
                await context.Lancamentos.CountAsync());

            Assert.Equal(
                350m,
                await context.Lancamentos.SumAsync(l => l.Valor));

            Assert.Equal(
                1,
                await context.Categorias.CountAsync());

            Assert.False(context.ChangeTracker.HasChanges());

            Assert.Empty(context.ChangeTracker.Entries());
        }


    }
}
