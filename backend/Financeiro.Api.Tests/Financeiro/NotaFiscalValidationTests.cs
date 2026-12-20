using Financeiro.Api.Models.DTO;
using FinanceiroApi.Services;
using System.Collections.Generic;
using Xunit;

namespace Financeiro.Api.Tests.Financeiro;

public class NotaFiscalValidationTests
{
    private readonly NotaFiscalValidationService _service = new();

    private static PythonRespostaDto CriarNota(
        double quantidade = 1,
        decimal preco = 10m,
        decimal? valorTotal = 10m,
        decimal? subtotal = 10m,
        decimal? desconto = 0m,
        decimal? valorPago = 10m)
    {
        return new PythonRespostaDto
        {
            Estabelecimento = "SUPERMERCADO TESTE",
            CategoriaPrincipal = "Supermercado",
            DataEmissao = "19/12/2026",
            TextoBruto = "NOTA FISCAL DE TESTE",
            Subtotal = subtotal,
            Desconto = desconto,
            ValorPago = valorPago,

            Itens = new List<ItemPythonDto>
            {
                new ItemPythonDto
                {
                    Descricao = "PRODUTO TESTE",
                    Categoria = "Mercearia",
                    Quantidade = quantidade,
                    Preco = preco,
                    Unidade = "un",
                    ValorTotal = valorTotal
                }
            }
        };
    }

    [Fact]
    public void Deve_Aprovar_ValorFiscal_Igual_Subtotal()
    {
        var nota = CriarNota();

        var resultado = _service.Validar(nota);

        Assert.True(resultado.Valido, resultado.Mensagem);
    }

    [Fact]
    public void Deve_Priorizar_ValorFiscal()
    {
        var nota = CriarNota(
            quantidade: 2,
            preco: 5m,
            valorTotal: 9.90m,
            subtotal: 9.90m,
            valorPago: 9.90m);

        var resultado = _service.Validar(nota);

        Assert.True(resultado.Valido, resultado.Mensagem);
    }

    [Fact]
    public void Deve_Aceitar_Item_Sem_ValorTotal()
    {
        var nota = CriarNota(
            quantidade: 2,
            preco: 5m,
            valorTotal: null,
            subtotal: 10m);

        var resultado = _service.Validar(nota);

        Assert.True(resultado.Valido, resultado.Mensagem);
    }

    [Fact]
    public void Deve_Arredondar_Valor_Calculado()
    {
        var nota = CriarNota(
            quantidade: 1.005,
            preco: 1m,
            valorTotal: null,
            subtotal: 1.06m,
            valorPago: 1.06m);

        var resultado = _service.Validar(nota);

        Assert.True(resultado.Valido, resultado.Mensagem);
    }

    [Fact]
    public void Deve_Aceitar_Divergencia_De_Um_Centavo()
    {
        var nota = CriarNota(
            subtotal: 10.01m);

        var resultado = _service.Validar(nota);

        Assert.True(resultado.Valido, resultado.Mensagem);
    }

    [Fact]
    public void Deve_Aceitar_Limite_De_Tolerancia()
    {
        var nota = CriarNota(
            subtotal: 10.05m);

        var resultado = _service.Validar(nota);

        Assert.True(resultado.Valido, resultado.Mensagem);
    }

    [Fact]
    public void Deve_Rejeitar_Divergencia_Acima_Da_Tolerancia()
    {
        var nota = CriarNota(
            subtotal: 10.06m);

        var resultado = _service.Validar(nota);

        Assert.False(resultado.Valido);
    }

    [Fact]
    public void Deve_Rejeitar_ValorFiscal_Negativo()
    {
        var nota = CriarNota(
            valorTotal: -10m);

        var resultado = _service.Validar(nota);

        Assert.False(resultado.Valido);
    }

    [Fact]
    public void Deve_Rejeitar_ValorFiscal_Com_Tres_Decimais()
    {
        var nota = CriarNota(
            valorTotal: 10.001m);

        var resultado = _service.Validar(nota);

        Assert.False(resultado.Valido);
    }

    [Fact]
    public void Deve_Rejeitar_Total_De_Produtos_Zerado()
    {
        var nota = CriarNota(
            preco: 0m,
            valorTotal: 0m);

        var resultado = _service.Validar(nota);

        Assert.False(resultado.Valido);
    }

    [Fact]
    public void Deve_Rejeitar_Subtotal_Negativo()
    {
        var nota = CriarNota(
            subtotal: -10m);

        var resultado = _service.Validar(nota);

        Assert.False(resultado.Valido);
    }

    [Fact]
    public void Deve_Aprovar_Nota_Com_Desconto()
    {
        var nota = CriarNota(
            quantidade: 2,
            preco: 10m,
            valorTotal: 20m,
            subtotal: 20m,
            desconto: 2m,
            valorPago: 18m);

        var resultado = _service.Validar(nota);

        Assert.True(resultado.Valido, resultado.Mensagem);
    }


}