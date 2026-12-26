
using Financeiro.Api.Models;
using Financeiro.Api.Models.DTO;
using FinanceiroApi.Data;
using FinanceiroApi.Models;
using Microsoft.EntityFrameworkCore;
using System.Globalization;
using System.Text.RegularExpressions;

namespace FinanceiroApi.Services
{
    public class ImportacaoNotaService
    {
        private readonly IDbContextFactory<AppDbContext> _contextFactory;
        private readonly CultureInfo _culturaBr = new CultureInfo("pt-BR");
        private readonly IConfiguration _configuration;

        // CI-022 - Validação dos dados da nota fiscal
        private readonly NotaFiscalValidationService _notaFiscalValidationService;

        public ImportacaoNotaService(
            IDbContextFactory<AppDbContext> contextFactory,
            IConfiguration configuration,
            NotaFiscalValidationService notaFiscalValidationService)
        {
            _contextFactory = contextFactory;
            _configuration = configuration;

            // CI-022
            _notaFiscalValidationService = notaFiscalValidationService;
        }

        // ============================================================
        // MÉTODO PRINCIPAL
        // ============================================================

        public async Task<Lancamento> ProcessarPdfNota(
            Stream arquivoStream,
            string userId)
        {
            Console.WriteLine($"USER ID RECEBIDO: {userId}");
            Console.WriteLine("\n==== [.NET] INTEGRANDO COM MICROSERVIÇO PYTHON ====");
            Console.WriteLine("[IMPORTACAO-NOTA] versão reconstruída 2026-09-28-fix1");

            var lancamento = CriarLancamentoBase(userId);

            string textoBrutoDoPdf = string.Empty;
            PythonRespostaDto dadosMapeados = null;
            bool dataCarregadaPeloPython = false;

            // ========================================================
            // 1. ENVIA O PDF PARA O PYTHON
            // ========================================================

            using (var client = new HttpClient())
            using (var content = new MultipartFormDataContent())
            {
                arquivoStream.Position = 0;

                var streamContent = new StreamContent(arquivoStream);

                content.Add(
                    streamContent,
                    "file",
                    "nota_upload.pdf"
                );

                try
                {
                    var pythonUrl = _configuration["PythonServiceUrl"];

                    if (string.IsNullOrWhiteSpace(pythonUrl))
                    {
                        throw new Exception(
                            "PythonServiceUrl não foi configurada."
                        );
                    }

                    var respostaPython = await client.PostAsync(
                        $"{pythonUrl}/extrair-nota",
                        content
                    );

                    // CI-022 - Preserva mensagens de validação conhecidas do Python
                    if (respostaPython.StatusCode ==
                        System.Net.HttpStatusCode.UnprocessableEntity)
                    {
                        var conteudoErroPython =
                            await respostaPython.Content.ReadAsStringAsync();

                        string mensagemValidacao =
                            "O documento enviado não foi reconhecido " +
                            "como uma nota fiscal válida.";

                        try
                        {
                            using var documentoErro =
                                System.Text.Json.JsonDocument.Parse(conteudoErroPython);

                            if (documentoErro.RootElement.ValueKind ==
                                    System.Text.Json.JsonValueKind.Object &&
                                documentoErro.RootElement.TryGetProperty(
                                    "detail", out var detalhe) &&
                                detalhe.ValueKind ==
                                    System.Text.Json.JsonValueKind.String)
                            {
                                var mensagemPython = detalhe.GetString();

                                // Permite somente mensagens conhecidas e seguras.
                                mensagemValidacao = mensagemPython switch
                                {
                                    "O arquivo PDF está corrompido ou possui uma estrutura inválida."
                                        => mensagemPython,

                                    "O arquivo PDF está protegido por senha."
                                        => mensagemPython,

                                    "O arquivo PDF não permite a extração de texto."
                                        => mensagemPython,

                                    "Não foi possível identificar a data de emissão."
                                        => mensagemPython,

                                    "A data de emissão da nota fiscal é inválida."
                                        => mensagemPython,

                                    "A nota fiscal possui uma data de emissão futura."
                                        => mensagemPython,

                                    "Não foi possível identificar o estabelecimento da nota fiscal."
                                        => mensagemPython,

                                    "Não foi possível concluir a extração de todos os produtos da nota fiscal."
                                        => mensagemPython,

                                    "Não foi possível identificar a quantidade de um produto."
                                        => mensagemPython,

                                    "A nota fiscal contém uma quantidade inválida."
                                        => mensagemPython,

                                    "A nota fiscal contém um preço unitário inválido."
                                        => mensagemPython,

                                    "A nota fiscal contém um produto com extração incompleta."
                                        => mensagemPython,

                                    "Nenhum produto válido foi identificado na nota fiscal."
                                        => mensagemPython,

                                    "O valor total dos produtos da nota fiscal é inválido."
                                        => mensagemPython,

                                    "O subtotal da nota fiscal é inválido."
                                        => mensagemPython,

                                    "O desconto da nota fiscal é inválido."
                                        => mensagemPython,

                                    "O valor pago da nota fiscal é inválido."
                                        => mensagemPython,

                                    "O total dos produtos extraídos não corresponde ao subtotal informado na nota fiscal."
                                        => mensagemPython,

                                    _ => mensagemValidacao
                                };
                            }
                        }
                        catch (System.Text.Json.JsonException)
                        {
                            Console.WriteLine(
                                "[CI-022] Resposta de validação do Python inválida."
                            );
                        }

                        Console.WriteLine(
                            $"[CI-022] Documento rejeitado: {mensagemValidacao}"
                        );

                        throw new System.ComponentModel.DataAnnotations
                            .ValidationException(mensagemValidacao);
                    }

                    if (!respostaPython.IsSuccessStatusCode)
                    {
                        var erroPython =
                            await respostaPython.Content.ReadAsStringAsync();

                        throw new Exception(
                            $"O microsserviço Python retornou erro: " +
                            $"{respostaPython.StatusCode}. " +
                            $"Detalhes: {erroPython}"
                        );
                    }

                    // ====================================================
                    // 2. LÊ O JSON RETORNADO PELO PYTHON
                    // ====================================================

                    var jsonPython =
                        await respostaPython.Content.ReadAsStringAsync();

                    Console.WriteLine(
                        "\n========== JSON RETORNADO PELO PYTHON =========="
                    );

                    Console.WriteLine(jsonPython);

                    Console.WriteLine(
                        "================================================\n"
                    );

                    // ====================================================
                    // Desserialização
                    // ====================================================

                    var jsonOptions =
                        new System.Text.Json.JsonSerializerOptions
                        {
                            PropertyNameCaseInsensitive = true
                        };

                    dadosMapeados =
                        System.Text.Json.JsonSerializer.Deserialize<PythonRespostaDto>(
                            jsonPython,
                            jsonOptions
                        );

                    // ====================================================
                    // CI-022 - VALIDAÇÃO DOS DADOS DA NOTA FISCAL
                    // ====================================================

                    var validacaoNota =
                        _notaFiscalValidationService.Validar(dadosMapeados);

                    if (!validacaoNota.Valido)
                    {
                        throw new System.ComponentModel.DataAnnotations
                            .ValidationException(validacaoNota.Mensagem);
                    }

                    // ====================================================
                    // LOG DOS DADOS RECEBIDOS
                    // ====================================================

                    Console.WriteLine(
                        $"[PYTHON] Estabelecimento: " +
                        $"{dadosMapeados.Estabelecimento}"
                    );

                    Console.WriteLine(
                        $"[PYTHON] CategoriaPrincipal: " +
                        $"{dadosMapeados.CategoriaPrincipal}"
                    );

                    Console.WriteLine(
                        $"[PYTHON] DataEmissao: " +
                        $"{dadosMapeados.DataEmissao}"
                    );

                    Console.WriteLine(
                        $"[PYTHON] Quantidade de itens: " +
                        $"{dadosMapeados.Itens?.Count ?? 0}"
                    );

                    // ====================================================
                    // 3. DADOS DO LANÇAMENTO
                    // ====================================================

                    lancamento.Descricao =
                        !string.IsNullOrWhiteSpace(
                            dadosMapeados.Estabelecimento)
                            ? dadosMapeados.Estabelecimento.Trim()
                            : "Lançamento importado";

                    // CI-023 - Identificação do estabelecimento emitente
                    lancamento.CnpjEmitente =
                        ValidarCampoOpcional(dadosMapeados.CnpjEmitente, 14);

                    textoBrutoDoPdf =
                        dadosMapeados.TextoBruto ?? string.Empty;

                    // ====================================================
                    // 4. DATA
                    // ====================================================

                    if (!string.IsNullOrWhiteSpace(
                            dadosMapeados.DataEmissao) &&
                        DateTime.TryParse(
                            dadosMapeados.DataEmissao,
                            out DateTime dataPython))
                    {
                        lancamento.DataEmissao = dataPython.Date;
                        lancamento.Data = dataPython.Date;

                        dataCarregadaPeloPython = true;
                    }

                    // ====================================================
                    // 5. ITENS
                    // ====================================================




                    lancamento.Itens =
          (dadosMapeados.Itens ?? new List<ItemPythonDto>())
          .Where(i => i != null)
          .Select(i =>
          {
              // CI-024 - Valida a rastreabilidade do valor fiscal
              var rastreabilidade =
                  RastreabilidadeValorTotalService.Validar(
                      i.ValorTotal,
                      i.OrigemValorTotal,
                      i.MetodoExtracaoValorTotal
                  );

              return new ItemLancamento
              {
                  Descricao =
                      i.Descricao?.Trim() ?? string.Empty,

                  // CI-023 - Normalização e identificação
                  DescricaoNormalizada =
                      ValidarCampoOpcional(
                          i.DescricaoNormalizada, 255
                      ),

                  CodigoProduto =
                      ValidarCampoOpcional(
                          i.CodigoProduto, 100
                      ),

                  IdentificadorProduto =
                      ValidarCampoOpcional(
                          i.IdentificadorProduto, 115
                      ),

                  // CI-023 - Preserva a categoria de cada produto
                  Categoria =
                      string.IsNullOrWhiteSpace(i.Categoria)
                          ? "Geral"
                          : i.Categoria.Trim(),

                  Quantidade = i.Quantidade,

                  // CI-023 - Preserva o valor fiscal do item
                  ValorTotal = i.ValorTotal,

                  // CI-024 - Preserva a origem validada
                  OrigemValorTotal =
                      rastreabilidade.OrigemValorTotal,

                  MetodoExtracaoValorTotal =
                      rastreabilidade.MetodoExtracaoValorTotal,

                  // CI-022 - Preserva a unidade extraída
                  Unidade =
                      i.Unidade?.Trim().ToLowerInvariant(),

                  Preco = i.Preco,

                  Comprado = true
              };
          })
          .ToList();



                }
                // CI-022 - Preserva a exceção de validação
                catch (System.ComponentModel.DataAnnotations.ValidationException)
                {
                    Console.WriteLine(
                        "[CI-022] Documento rejeitado na validação da nota fiscal."
                    );

                    throw;
                }
                catch (Exception ex)
                {
                    Console.WriteLine(
                        $"[.NET ERRO CRÍTICO] " +
                        $"Falha ao comunicar com o Python: {ex.Message}"
                    );

                    throw new Exception(
                        "Falha ao processar PDF pelo serviço Python.",
                        ex
                    );
                }
            }

            // ============================================================
            // 6. FALLBACK DA DATA
            // ============================================================

            if (!dataCarregadaPeloPython)
            {
                ExtrairDataDoPdf(
                    textoBrutoDoPdf,
                    lancamento
                );
            }

            // Executa somente as operações de banco em transação.
            // O serviço Python é chamado uma única vez, fora da transação.
            await using var strategyContext = await _contextFactory.CreateDbContextAsync();
            var strategy = strategyContext.Database.CreateExecutionStrategy();

            return await strategy.ExecuteAsync(async () =>
            {
                // Cada tentativa utiliza um contexto e entidades novos.
                await using var context = await _contextFactory.CreateDbContextAsync();
                await using var transaction = await context.Database.BeginTransactionAsync();


                var tentativa = CriarLancamentoBase(userId);

                tentativa.Descricao = lancamento.Descricao;
                tentativa.DataEmissao = lancamento.DataEmissao;
                tentativa.Data = lancamento.Data;

                // CI-023 - Preserva o CNPJ durante a transação
                tentativa.CnpjEmitente = lancamento.CnpjEmitente;




                tentativa.Itens = lancamento.Itens
         .Select(item => new ItemLancamento
         {
             Descricao = item.Descricao,

             // CI-023 - Preserva os dados durante a transação
             DescricaoNormalizada = item.DescricaoNormalizada,

             CodigoProduto = item.CodigoProduto,

             IdentificadorProduto = item.IdentificadorProduto,

             Categoria = item.Categoria,

             Quantidade = item.Quantidade,

             ValorTotal = item.ValorTotal,

             // CI-024 - Preserva a rastreabilidade fiscal
             // durante cada tentativa da transação.
             OrigemValorTotal = item.OrigemValorTotal,

             MetodoExtracaoValorTotal =
                 item.MetodoExtracaoValorTotal,

             Unidade = item.Unidade,

             Preco = item.Preco,

             Comprado = item.Comprado

         }).ToList();




                var resultado = await PersistirNotaAsync(
                    context, tentativa, userId, dadosMapeados, textoBrutoDoPdf);

                await transaction.CommitAsync();
                return resultado;
            });
        }

        private async Task<Lancamento> PersistirNotaAsync(
            AppDbContext context,
            Lancamento lancamento,
            string userId,
            PythonRespostaDto dadosMapeados,
            string textoBrutoDoPdf)
        {
            // ============================================================
            // 7. GARANTE CATEGORIA GERAL
            // ============================================================

            var categoriaGeral =
                await context.Categorias
                    .FirstOrDefaultAsync(c =>
                        c.UsuarioId == userId &&
                        c.Nome.ToLower() == "geral");

            if (categoriaGeral == null)
            {
                categoriaGeral = new Categoria
                {
                    Nome = "Geral",
                    UsuarioId = userId,
                    MetaMensal = 0,
                    CorHex = "#607D8B"
                };

                context.Categorias.Add(categoriaGeral);

                await context.SaveChangesAsync();
            }

            // 8. CLASSIFICAÇÃO PRINCIPAL DO LANÇAMENTO
            //
            // A categoria do LANÇAMENTO representa o tipo de estabelecimento.
            // A categoria do Python continua sendo usada individualmente nos itens.
            // ============================================================

            string categoriaEstabelecimento =
                ClassificarEstabelecimentoFallback(
                    lancamento.Descricao
                );

            string nomeCategoriaPrincipal;

            if (!string.Equals(
                    categoriaEstabelecimento,
                    "Geral",
                    StringComparison.OrdinalIgnoreCase))
            {
                nomeCategoriaPrincipal = categoriaEstabelecimento;
            }
            else
            {
                nomeCategoriaPrincipal =
                    NormalizarCategoriaPrincipal(
                        dadosMapeados?.CategoriaPrincipal
                    );
            }

            if (string.IsNullOrWhiteSpace(nomeCategoriaPrincipal))
            {
                nomeCategoriaPrincipal = "Geral";
            }

            Console.WriteLine(
                $"[CATEGORIA LANÇAMENTO] " +
                $"Estabelecimento: {lancamento.Descricao} | " +
                $"Python: {dadosMapeados?.CategoriaPrincipal} | " +
                $"Final: {nomeCategoriaPrincipal}"
            );

            // 10. BUSCA CATEGORIA NO BANCO TRATANDO ACENTOS
            var todasCategoriasUsuario = await context.Categorias
                .Where(c => c.UsuarioId == userId)
                .ToListAsync();

            string nomeBuscaNormalizado = RemoverAcentos(nomeCategoriaPrincipal).ToLowerInvariant();

            var categoriaNotaEncontrada = todasCategoriasUsuario
                .FirstOrDefault(c => RemoverAcentos(c.Nome).ToLowerInvariant() == nomeBuscaNormalizado);

            // 11. CRIA SE NÃO EXISTIR
            if (categoriaNotaEncontrada == null)
            {
                categoriaNotaEncontrada = new Categoria
                {
                    Nome = nomeCategoriaPrincipal,
                    UsuarioId = userId,
                    MetaMensal = 0,
                    CorHex = "#" + new Random().Next(0x1000000).ToString("X6")
                };

                context.Categorias.Add(categoriaNotaEncontrada);
                await context.SaveChangesAsync();

                todasCategoriasUsuario.Add(categoriaNotaEncontrada);
            }

            // 12. ATRIBUI CORRETAMENTE AO LANÇAMENTO
            lancamento.CategoriaId = categoriaNotaEncontrada.Id;
            lancamento.CategoriaRef = categoriaNotaEncontrada;

            // ============================================================
            // 13. CARREGA CATEGORIAS DO USUÁRIO
            // ============================================================

            var todasCategorias =
                await context.Categorias
                    .Where(c => c.UsuarioId == userId)
                    .ToListAsync();

            // ============================================================
            // 14. CLASSIFICA OS ITENS
            //
            // Aqui NÃO usamos a categoria principal.
            //
            // Cada item recebe:
            //
            // Python Itens[].Categoria
            //
            // ============================================================

            foreach (var item in lancamento.Itens)
            {
                if (item == null)
                    continue;

                // ========================================================
                // Procura o item correspondente no retorno do Python
                // ========================================================


                // ========================================================
                // CI-023 - Utiliza a categoria recebida diretamente do Python
                // ========================================================

                string nomeCategoriaItem =
                    string.IsNullOrWhiteSpace(item.Categoria)
                        ? "Geral"
                        : item.Categoria.Trim();

                nomeCategoriaItem =
                    NormalizarNomeCategoria(nomeCategoriaItem);


                // ========================================================
                // Se o Python não classificou o item,
                // utiliza Geral.
                // ========================================================

                if (string.IsNullOrWhiteSpace(
                        nomeCategoriaItem))
                {
                    nomeCategoriaItem = "Geral";
                }

                nomeCategoriaItem =
                    NormalizarNomeCategoria(
                        nomeCategoriaItem
                    );

                Console.WriteLine(
                    $"[ITEM] {item.Descricao} -> " +
                    $"Categoria: {nomeCategoriaItem}"
                );

                // ========================================================
                // PROCURA CATEGORIA DO ITEM
                // ========================================================

                var categoriaItemEncontrada =
                    todasCategorias.FirstOrDefault(c =>
                        c.Nome.Equals(
                            nomeCategoriaItem,
                            StringComparison.OrdinalIgnoreCase
                        ));

                // ========================================================
                // CRIA CATEGORIA DO ITEM SE NÃO EXISTIR
                // ========================================================

                if (categoriaItemEncontrada == null)
                {
                    categoriaItemEncontrada = new Categoria
                    {
                        Nome = nomeCategoriaItem,
                        UsuarioId = userId,
                        MetaMensal = 0,
                        CorHex = "#" +
                            new Random()
                                .Next(0x1000000)
                                .ToString("X6")
                    };

                    context.Categorias.Add(
                        categoriaItemEncontrada
                    );

                    await context.SaveChangesAsync();

                    todasCategorias.Add(
                        categoriaItemEncontrada
                    );
                }

                // ========================================================
                // ATRIBUI CATEGORIA AO ITEM
                // ========================================================

                item.UsuarioId = userId;

                item.CategoriaId =
                    categoriaItemEncontrada.Id;

                item.Categoria =
                    categoriaItemEncontrada.Nome;

                item.CategoriaRef =
                    categoriaItemEncontrada;
            }

            // ============================================================
            // 15. TIPO
            // ============================================================

            lancamento.Tipo = "despesa";

            // ============================================================
            // 16. SOMA DOS ITENS
            // CI-023 - Prioriza o valor total fiscal
            // ============================================================

            decimal somaItens =
                lancamento.Itens.Sum(it =>
                    it.ValorTotal ??
                    Math.Round(
                        (decimal)it.Quantidade * it.Preco,
                        2,
                        MidpointRounding.AwayFromZero
                    )
                );


            // ============================================================
            // 17. VALOR PAGO
            // CI-022 - INTEGRAÇÃO FINANCEIRA PYTHON E .NET
            // ============================================================

            // Prioriza o valor extraído pelo Python.
            // Utiliza a extração do .NET como alternativa.
            decimal valorPago =
                dadosMapeados?.ValorPago ??
                ExtrairValorPago(
                    textoBrutoDoPdf,
                    somaItens
                );

            // Validação financeira antes da persistência.
            if (somaItens <= 0 || valorPago <= 0)
            {
                throw new System.ComponentModel.DataAnnotations
                    .ValidationException(
                        "A nota fiscal não possui um valor financeiro válido."
                    );
            }

            // Registra o lançamento como despesa.
            lancamento.Valor = -Math.Abs(valorPago);

            // Valores financeiros extraídos da nota fiscal.
            lancamento.Subtotal =
                dadosMapeados?.Subtotal ?? somaItens;

            lancamento.Desconto =
                dadosMapeados?.Desconto;

            // Validação complementar do desconto.
            if (lancamento.Desconto.HasValue &&
                (lancamento.Desconto.Value < 0 ||
                 lancamento.Desconto.Value > lancamento.Subtotal))
            {
                throw new System.ComponentModel.DataAnnotations
                    .ValidationException(
                        "O desconto informado na nota fiscal é inválido."
                    );
            }

            Console.WriteLine(
                "[CI-022] Integração financeira validada."
            );


            // ============================================================
            // 18. VERIFICA SE A NOTA JÁ FOI IMPORTADA
            // ============================================================

            string descricaoDuplicidade =
                lancamento.Descricao?.Trim() ?? string.Empty;

            DateTime dataDuplicidade =
                lancamento.DataEmissao.Date;

            decimal valorDuplicidade =
                lancamento.Valor;

            bool notaJaImportada =
                await context.Lancamentos
                    .AsNoTracking()
                    .AnyAsync(l =>
                        l.UsuarioId == userId &&
                        l.Descricao == descricaoDuplicidade &&
                        l.DataEmissao.Date == dataDuplicidade &&
                        l.Valor == valorDuplicidade
                    );

            if (notaJaImportada)
            {
                Console.WriteLine(
                    $"[NOTA DUPLICADA] " +
                    $"Estabelecimento: {descricaoDuplicidade} | " +
                    $"Data: {dataDuplicidade:dd/MM/yyyy} | " +
                    $"Valor: {valorDuplicidade:C2}"
                );

                throw new InvalidOperationException(
                    $"Esta nota já foi importada anteriormente. " +
                    $"Estabelecimento: {descricaoDuplicidade}, " +
                    $"Data: {dataDuplicidade:dd/MM/yyyy}, " +
                    $"Valor: {Math.Abs(valorDuplicidade):C2}."
                );
            }

            // ============================================================
            // 19. DATA DE IMPORTAÇÃO
            // ============================================================

            TimeZoneInfo fusoBrasilia;

            try
            {
                fusoBrasilia =
                    TimeZoneInfo.FindSystemTimeZoneById(
                        "E. South America Standard Time"
                    );
            }
            catch (TimeZoneNotFoundException)
            {
                fusoBrasilia =
                    TimeZoneInfo.FindSystemTimeZoneById(
                        "America/Sao_Paulo"
                    );
            }

            lancamento.DataImportacao =
                TimeZoneInfo.ConvertTimeFromUtc(
                    DateTime.UtcNow,
                    fusoBrasilia
                );

            // ============================================================
            // 20. SALVA LANÇAMENTO
            // ============================================================

            context.Lancamentos.Add(lancamento);

            await context.SaveChangesAsync();

            // ============================================================
            // 21. ATUALIZA ESTOQUE
            // ============================================================

            await AtualizarEstoquePorNota(
                context,
                lancamento,
                userId,
                todasCategorias
            );

            // ============================================================
            // 22. LOG FINAL
            // ============================================================

            Console.WriteLine(
                "\n========== RESULTADO FINAL =========="
            );

            Console.WriteLine(
                $"Estabelecimento: {lancamento.Descricao}"
            );

            Console.WriteLine(
                $"Categoria lançamento: " +
                $"{categoriaNotaEncontrada.Nome}"
            );

            Console.WriteLine(
                $"Quantidade de itens: " +
                $"{lancamento.Itens.Count}"
            );

            foreach (var item in lancamento.Itens)
            {
                Console.WriteLine(
                    $"  - {item.Descricao} -> " +
                    $"{item.Categoria}"
                );
            }

            Console.WriteLine(
                $"Valor: {lancamento.Valor}"
            );

            Console.WriteLine(
                "==== [.NET] FLUXO DE COMPILAÇÃO E SALVAMENTO CONCLUÍDO ====\n"
            );

            return lancamento;
        }

        // ============================================================
        // NORMALIZA CATEGORIA PRINCIPAL
        // ============================================================

        private string NormalizarCategoriaPrincipal(
            string categoria)
        {
            if (string.IsNullOrWhiteSpace(categoria))
                return "Geral";

            string texto =
                RemoverAcentos(categoria)
                    .Trim()
                    .ToUpperInvariant();

            if (texto.Contains("SUPERMERC"))
                return "Supermercado";

            if (texto.Contains("FARMAC"))
                return "Farmácia";

            if (texto.Contains("ESTACION"))
                return "Estacionamento";

            if (texto.Contains("POSTO"))
                return "Combustível";

            if (texto.Contains("RESTAUR"))
                return "Restaurante";

            if (texto.Contains("LANCH"))
                return "Alimentação";

            if (texto.Contains("TRANSPORTE"))
                return "Transporte";

            if (texto.Contains("SAUDE"))
                return "Saúde";

            if (texto.Contains("EDUCAC"))
                return "Educação";

            if (texto.Contains("VESTUARIO") ||
                texto.Contains("ROUPA"))
                return "Vestuário";

            if (texto.Contains("ELETRON"))
                return "Eletrônicos";

            if (texto.Contains("LAZER"))
                return "Lazer";

            if (texto == "GERAL")
                return "Geral";

            return categoria.Trim();
        }

        // ============================================================
        // FALLBACK PELO ESTABELECIMENTO
        // ============================================================

        private string ClassificarEstabelecimentoFallback(
            string estabelecimento)
        {
            if (string.IsNullOrWhiteSpace(estabelecimento))
                return "Geral";

            string texto =
                RemoverAcentos(estabelecimento)
                    .ToUpperInvariant();

            // Supermercados
            if (texto.Contains("SONDA") ||
                texto.Contains("WMS") ||
                texto.Contains("WALMART") ||
                texto.Contains("ASSAI") ||
                texto.Contains("SENDAS") ||
                texto.Contains("ATACADAO") ||
                texto.Contains("CARREFOUR") ||
                texto.Contains("PAO DE ACUCAR") ||
                texto.Contains("SUPERMERC") ||
                texto.Contains("MERCADO"))
            {
                return "Supermercado";
            }

            // Farmácias
            if (texto.Contains("DROGASIL") ||
                texto.Contains("DROGA RAIA") ||
                texto.Contains("RAIADROGASIL") ||
                texto.Contains("DROGARIA") ||
                texto.Contains("FARMAC"))
            {
                return "Farmácia";
            }

            // Estacionamentos
            if (texto.Contains("ESTAPAR") ||
                texto.Contains("ESTACIONAMENTO") ||
                texto.Contains("PARKING") ||
                texto.Contains("PARK"))
            {
                return "Estacionamento";
            }

            // Combustível
            if (texto.Contains("POSTO") ||
                texto.Contains("IPIRANGA") ||
                texto.Contains("SHELL") ||
                texto.Contains("PETROBRAS") ||
                texto.Contains("BR MANIA"))
            {
                return "Combustível";
            }

            return "Geral";
        }

        // ============================================================
        // NORMALIZA CATEGORIA DOS ITENS
        // ============================================================

        private string NormalizarNomeCategoria(
            string categoria)
        {
            if (string.IsNullOrWhiteSpace(categoria))
                return "Geral";

            string texto =
                RemoverAcentos(categoria)
                    .Trim()
                    .ToUpperInvariant();

            if (texto == "GERAL")
                return "Geral";

            if (texto.Contains("LATIC"))
                return "Laticínios e Frios";

            if (texto.Contains("FRIOS"))
                return "Laticínios e Frios";

            if (texto.Contains("MERCEARIA"))
                return "Mercearia";

            if (texto.Contains("LIMPEZA"))
                return "Limpeza";

            if (texto.Contains("PADARIA"))
                return "Padaria";

            if (texto.Contains("HORTIFRUT"))
                return "Hortifruti";

            if (texto.Contains("BEBIDA"))
                return "Bebidas";

            if (texto.Contains("PET"))
                return "Pet Shop";

            if (texto.Contains("HIGIENE"))
                return "Higiene e Saúde";

            if (texto.Contains("SAUDE"))
                return "Higiene e Saúde";

            if (texto.Contains("SNACK") ||
                texto.Contains("DOCE"))
                return "Snacks e Doces";

            // CI-023 - Normalização das novas categorias
            if (texto == "ACOUGUE")
                return "Açougue";

            if (texto == "UTILIDADES")
                return "Utilidades";

            if (texto.Contains("FARMAC"))
                return "Farmácia";

            return categoria.Trim();
        }

        // ============================================================
        // NORMALIZA TEXTO PARA COMPARAR ITEM
        // ============================================================

        private string NormalizarTexto(string texto)
        {
            if (string.IsNullOrWhiteSpace(texto))
                return string.Empty;

            return RemoverAcentos(texto)
                .Trim()
                .ToUpperInvariant()
                .Replace(" ", "")
                .Replace("-", "")
                .Replace(".", "")
                .Replace(",", "");
        }

        // ============================================================
        // REMOVE ACENTOS
        // ============================================================

        private string RemoverAcentos(string texto)
        {
            if (string.IsNullOrWhiteSpace(texto))
                return string.Empty;

            var normalized =
                texto.Normalize(
                    System.Text.NormalizationForm.FormD
                );

            var chars =
                normalized
                    .Where(c =>
                        System.Globalization.CharUnicodeInfo
                            .GetUnicodeCategory(c) !=
                        System.Globalization.UnicodeCategory.NonSpacingMark)
                    .ToArray();

            return new string(chars)
                .Normalize(
                    System.Text.NormalizationForm.FormC
                );
        }

        // ============================================================
        // INTELIGÊNCIA LEGADA
        // ============================================================

        private int DeterminarCategoriaInteligente(
            Lancamento lancamento,
            List<Categoria> categorias,
            string textoBruto)
        {
            string textoParaMapear =
                (lancamento.Descricao + " " + textoBruto)
                .ToLower();

            foreach (var cat in categorias)
            {
                if (!string.IsNullOrEmpty(cat.PalavrasChave))
                {
                    var palavras =
                        cat.PalavrasChave.Split(
                            ',',
                            StringSplitOptions.RemoveEmptyEntries
                        );

                    foreach (var p in palavras)
                    {
                        string palavraChaveLimpa =
                            p.Trim().ToLower();

                        if (!string.IsNullOrEmpty(
                                palavraChaveLimpa) &&
                            textoParaMapear.Contains(
                                palavraChaveLimpa))
                        {
                            return cat.Id;
                        }
                    }
                }
            }

            string categoriaNotaSub =
                ClassificarNotaPorItens(
                    lancamento.Itens.ToList()
                );

            string nomeAlvo =
                categoriaNotaSub
                    .ToLower()
                    .Trim() switch
                {
                    "mercearia" => "mercearia",

                    "laticínios e frios" or
                    "laticinios e frios"
                        => "laticínios e frios",

                    "snacks e doces"
                        => "snacks e doces",

                    "padaria"
                        => "padaria",

                    "acougue" or
                    "açougue"
                        => "açougue",

                    "bebidas"
                        => "bebidas",

                    "limpeza"
                        => "limpeza",

                    "higiene e saúde" or
                    "higiene e saude" or
                    "higiene"
                        => "higiene",

                    "farmácia" or
                    "farmacia"
                        => "farmácia",

                    "hortifruti"
                        => "hortifruti",

                    "pet shop" or
                    "petshop"
                        => "pet shop",

                    "automóvel" or
                    "automovel"
                        => "automóvel",

                    "estacionamento"
                        => "estacionamento",

                    "suplementos"
                        => "suplementos",

                    "lazer"
                        => "lazer",

                    "educação" or
                    "educacao"
                        => "educação",

                    "roupas"
                        => "roupas",

                    _ => "geral"
                };

            var categoriaFinal =
                categorias.FirstOrDefault(
                    c =>
                        c.Nome.ToLower().Trim() ==
                        nomeAlvo);

            if (categoriaFinal != null &&
                categoriaFinal.Id != 1)
            {
                return categoriaFinal.Id;
            }

            var fallbackDespesa =
                categorias.FirstOrDefault(
                    c =>
                        c.Nome.Contains("Mercearia") ||
                        c.Nome.Contains("Geral"))
                ?? categorias.FirstOrDefault(
                    c => c.Id != 1);

            return fallbackDespesa?.Id ?? 2;
        }

        // ============================================================
        // CLASSIFICAÇÃO AUTOMÁTICA DE PRODUTO
        // ============================================================

        private string ClassificarAutomaticamente(
            string nomeProduto)
        {
            if (string.IsNullOrEmpty(nomeProduto))
                return "Outros";

            string nome =
                RemoverAcentos(nomeProduto)
                    .ToUpperInvariant();

            var mapeamento =
                new Dictionary<string, string[]>
                {
                    {
                        "Laticínios e Frios",
                        new[]
                        {
                            "LEITE",
                            "NINHO",
                            "MUSSARELA",
                            "QUEIJO",
                            "DANONE",
                            "IOG",
                            "IOGURTE",
                            "RICOTA",
                            "APRESUNTADO",
                            "AURORA",
                            "BATAV",
                            "FERM",
                            "ELEGE"
                        }
                    },

                    {
                        "Mercearia",
                        new[]
                        {
                            "FEIJAO",
                            "ARROZ",
                            "TIO JOAO",
                            "MAC.D.BENTA",
                            "D.BENTA",
                            "OLEO",
                            "SOYA",
                            "AZEITE",
                            "ANDOR",
                            "ACUCAR",
                            "CAFE",
                            "3COR",
                            "CORACOES",
                            "CAPS",
                            "ATUM",
                            "MOLHO",
                            "EKMA",
                            "KISABOR",
                            "SAC ASSA",
                            "SACO",
                            "MAND",
                            "RAV",
                            "MEZZ",
                            "QJOS",
                            "MIX SA",
                            "GRANO",
                            "KICALDO",
                            "CAMIL"
                        }
                    },

                    {
                        "Limpeza",
                        new[]
                        {
                            "OMO",
                            "VANISH",
                            "LIMP.PERFUMADO",
                            "DETERG",
                            "AMAC",
                            "AMACITEL",
                            "DESINF",
                            "SANOL",
                            "ESPONJA",
                            "SCOTCH",
                            "BRITE",
                            "PAPEL",
                            "TOALHA",
                            "GLADE",
                            "DESODORIZADOR"
                        }
                    },

                    {
                        "Higiene e Saúde",
                        new[]
                        {
                            "SAB",
                            "DOVE",
                            "REXONA",
                            "DESOD",
                            "COLGATE",
                            "CREME DENT",
                            "SHAMP",
                            "KARITE",
                            "AERO",
                            "BWELL",
                            "MAG",
                            "500MG",
                            "REMEDIO",
                            "REMEDIOS",
                            "MEDICAMENTO",
                            "COMPRIMIDO",
                            "DIPIRONA",
                            "DORFLEX",
                            "FARMACIA"
                        }
                    },

                    {
                        "Hortifruti",
                        new[]
                        {
                            "BATATA",
                            "ALHO",
                            "PEPINO",
                            "ABOBORA",
                            "CEBOLA",
                            "TOMATE",
                            "BANANA",
                            "MACA"
                        }
                    },

                    {
                        "Snacks e Doces",
                        new[]
                        {
                            "BISCOITO",
                            "CLUB SOCIAL",
                            "BOMBOM",
                            "LACTA",
                            "SALG",
                            "ELMA",
                            "AMEND",
                            "DOCE",
                            "CRACKER",
                            "RANCHEIRO"
                        }
                    },

                    {
                        "Padaria",
                        new[]
                        {
                            "PAO",
                            "PULLMAN",
                            "BISNAGUITO",
                            "KIM",
                            "PAO FORMA KIM",
                            "PAO QJO MASSA",
                            "TORRADA",
                            "MASSA"
                        }
                    },

                    {
                        "Bebidas",
                        new[]
                        {
                            "REF",
                            "SPRITE",
                            "COCO",
                            "AGUA COCO",
                            "PURO COCO",
                            "AGUA",
                            "CRYSTAL",
                            "SUCO"
                        }
                    },

                    {
                        "Pet Shop",
                        new[]
                        {
                            "RACAO",
                            "PEDIGREE",
                            "DOG",
                            "CAT"
                        }
                    },

                    {
                        "Açougue",
                        new[]
                        {
                            "CARNE",
                            "FRANGO",
                            "LINGUICA",
                            "BIFE",
                            "PERD",
                            "PERDIGAO"
                        }
                    }
                };

            foreach (var categoria in mapeamento)
            {
                if (categoria.Value.Any(
                        keyword =>
                            nome.Contains(keyword)))
                {
                    return categoria.Key;
                }
            }

            return "Outros";
        }

        // ============================================================
        // CLASSIFICA NOTA PELOS ITENS
        // ============================================================

        private string ClassificarNotaPorItens(
            List<ItemLancamento> itens)
        {
            if (itens == null || !itens.Any())
                return "Outros";

            return itens
                .GroupBy(i => i.Categoria)
                .OrderByDescending(g => g.Count())
                .First()
                .Key;
        }

        // ============================================================
        // ATUALIZA ESTOQUE
        // ============================================================

        private async Task AtualizarEstoquePorNota(
            AppDbContext context,
            Lancamento lancamento,
            string userId,
            List<Categoria> categoriasDoUsuario)
        {
            if (lancamento.Itens == null ||
                !lancamento.Itens.Any())
            {
                return;
            }

            var estoqueUsuario =
                await context.Estoques
                    .Where(e => e.UsuarioId == userId)
                    .ToListAsync();

            foreach (var itemNota in lancamento.Itens)
            {

                // CI-022 - Normaliza o nome e a unidade do produto
                string descricaoNota =
                    CapitalizarTexto(itemNota.Descricao);

                string unidadeNota =
                    itemNota.Unidade?.Trim().ToLowerInvariant()
                    ?? throw new System.ComponentModel.DataAnnotations.ValidationException(
                        $"Unidade não identificada: {itemNota.Descricao}.");

                // CI-022 - Localiza produtos com nome e unidade compatíveis
                var itemEstoque =
                    estoqueUsuario.FirstOrDefault(e =>
                        string.Equals(
                            e.Nome?.Trim(),
                            descricaoNota,
                            StringComparison.OrdinalIgnoreCase)
                        &&
                        string.Equals(
                            e.UnidadeMedida?.Trim(),
                            unidadeNota,
                            StringComparison.OrdinalIgnoreCase));


                decimal quantidade = (decimal)itemNota.Quantidade;

                // CI-022 - Valida a precisão e os limites do MySQL
                const decimal quantidadeMaxima = 999999999.999m;

                if (quantidade <= 0m ||
                    quantidade > quantidadeMaxima ||
                    quantidade != Math.Round(quantidade, 3))
                {
                    throw new System.ComponentModel.DataAnnotations.ValidationException(
                        $"Quantidade inválida para o produto '{itemNota.Descricao}'.");
                }

                // CI-022 - Evita ultrapassar o limite do estoque
                if (itemEstoque != null &&
                    itemEstoque.Ativo &&
                    itemEstoque.QuantidadeAtual > quantidadeMaxima - quantidade)
                {
                    throw new System.ComponentModel.DataAnnotations.ValidationException(
                        $"Quantidade máxima de estoque excedida para '{itemNota.Descricao}'.");
                }

                decimal quantidadeAnterior = 0m;
                bool produtoReativado = false;

                if (itemEstoque != null)
                {
                    if (!itemEstoque.Ativo)
                    {
                        // CI-022 - Reativa sem recuperar o saldo antigo
                        itemEstoque.Ativo = true;
                        produtoReativado = true;

                        quantidadeAnterior = 0m;
                        itemEstoque.QuantidadeAtual = quantidade;
                    }
                    else
                    {
                        // CI-022 - Atualiza o saldo do produto ativo
                        quantidadeAnterior = itemEstoque.QuantidadeAtual;
                        itemEstoque.QuantidadeAtual += quantidade;
                    }
                }
                else
                {
                    string categoriaTexto =
                        itemNota.Categoria;

                    string nomeAlvo =
                        categoriaTexto switch
                        {
                            "Mercearia" or
                            "Laticínios e Frios" or
                            "Snacks e Doces" or
                            "Padaria"
                                => "Mercado",

                            "Limpeza"
                                => "Limpeza",

                            "Higiene e Saúde"
                                => "Higiene",

                            "Hortifruti"
                                => "Hortifruti",

                            "Acougue" or
                            "Açougue"
                                => "Açougue",

                            _
                                => "Geral"
                        };

                    var catCorrespondente =
                        categoriasDoUsuario.FirstOrDefault(
                            c =>
                                c.Nome.ToLower()
                                    .Contains(
                                        nomeAlvo.ToLower()) ||
                                nomeAlvo.ToLower()
                                    .Contains(
                                        c.Nome.ToLower()));

                    int categoriaIdItem =
                        catCorrespondente?.Id ??
                        lancamento.CategoriaId;

                    var novoItemDespensa =
                        new Estoque
                        {
                            Nome =
                                CapitalizarTexto(
                                    itemNota.Descricao),

                            QuantidadeAtual =
                                (decimal)itemNota.Quantidade,


                            QuantidadeMinima = 1.00m,

                            // CI-022 - Preserva a unidade de medida da nota fiscal
                            UnidadeMedida = itemNota.Unidade
                            ?? throw new System.ComponentModel.DataAnnotations.ValidationException(
                                $"Unidade não identificada: {itemNota.Descricao}."),
                            CategoriaId =
                            categoriaIdItem,
                            UsuarioId = userId
                        };

                    context.Estoques.Add(
                        novoItemDespensa);

                    estoqueUsuario.Add(
                        novoItemDespensa);

                    // CI-022 - Vincula o novo produto ao histórico
                    itemEstoque = novoItemDespensa;
                }

                // CI-022 - Registra a movimentação da importação
                var movimentacao = new EstoqueMovimentacao
                {
                    Estoque = itemEstoque,
                    LancamentoId = lancamento.Id,
                    UsuarioId = userId,

                    Tipo = "Entrada",
                    Origem = "ImportacaoNota",

                    Quantidade = quantidade,
                    QuantidadeAnterior = quantidadeAnterior,
                    QuantidadePosterior = itemEstoque.QuantidadeAtual,

                    DataMovimentacao = DateTime.UtcNow,

                    Observacao = produtoReativado
                        ? $"Produto reativado pela importação da nota #{lancamento.Id}"
                        : $"Entrada automática pela importação da nota #{lancamento.Id}"
                };

                context.EstoqueMovimentacoes.Add(movimentacao);
            }

            await context.SaveChangesAsync();
        }

        // ============================================================
        // CAPITALIZA TEXTO
        // ============================================================

        private string CapitalizarTexto(string texto)
        {
            if (string.IsNullOrWhiteSpace(texto))
                return string.Empty;

            texto = texto.Trim().ToLower();

            if (texto.Length > 80)
                texto = texto.Substring(0, 80);

            if (texto.Length == 1)
                return texto.ToUpper();

            return char.ToUpper(texto[0]) +
                   texto.Substring(1);
        }

        // ============================================================
        // EXTRAI DATA DO PDF
        // ============================================================

        private void ExtrairDataDoPdf(
            string textoBruto,
            Lancamento lancamento)
        {
            DateTime dataEmissao = DateTime.Now;
            bool dataEncontrada = false;

            var matchEmissao =
                Regex.Match(
                    textoBruto,
                    @"Emissão:\s*(\d{2}/\d{2}/\d{4})",
                    RegexOptions.IgnoreCase);

            if (matchEmissao.Success &&
                DateTime.TryParseExact(
                    matchEmissao.Groups[1].Value,
                    "dd/MM/yyyy",
                    _culturaBr,
                    DateTimeStyles.None,
                    out dataEmissao))
            {
                dataEncontrada = true;
            }

            if (!dataEncontrada)
            {
                var matchDataCompra =
                    Regex.Match(
                        textoBruto,
                        @"(\d{2}/\d{2}/\d{4}),\s*\d{2}:\d{2}",
                        RegexOptions.IgnoreCase);

                if (matchDataCompra.Success &&
                    DateTime.TryParseExact(
                        matchDataCompra.Groups[1].Value,
                        "dd/MM/yyyy",
                        _culturaBr,
                        DateTimeStyles.None,
                        out dataEmissao))
                {
                    dataEncontrada = true;
                }
            }

            lancamento.DataEmissao =
                dataEncontrada
                    ? dataEmissao.Date
                    : DateTime.Today;

            lancamento.Data =
                lancamento.DataEmissao;
        }

        // ============================================================
        // EXTRAI VALOR PAGO
        // ============================================================

        // ============================================================
        // CI-022 - EXTRAÇÃO SEGURA DO VALOR PAGO
        // ============================================================

        private decimal ExtrairValorPago(
            string texto,
            decimal somaItens)
        {
            if (string.IsNullOrWhiteSpace(texto))
            {
                throw new System.ComponentModel.DataAnnotations
                    .ValidationException(
                        "Não foi possível identificar o conteúdo da nota fiscal."
                    );
            }

            const string moeda =
                @"(\d{1,3}(?:\.\d{3})+,\d{2}|\d+[\.,]\d{2})(?![\d.,])";

            string[] padroes =
            {
        $@"Valor\s+a\s+pagar\s*(?:R\$)?\s*:?\s*{moeda}",
        $@"Valor\s+pago\s*(?:R\$)?\s*:?\s*{moeda}",
        $@"Valor\s+total\s*(?:R\$)?\s*:?\s*{moeda}"
    };

            foreach (string padrao in padroes)
            {
                var match = Regex.Match(
                    texto,
                    padrao,
                    RegexOptions.IgnoreCase);

                if (!match.Success)
                    continue;

                decimal valor = ConverterParaDecimal(
                    match.Groups[1].Value,
                    _culturaBr);

                if (valor <= 0)
                {
                    throw new System.ComponentModel.DataAnnotations
                        .ValidationException(
                            "O valor financeiro da nota fiscal é inválido."
                        );
                }

                Console.WriteLine(
                    "[CI-022] Valor financeiro identificado."
                );

                return valor;
            }

            throw new System.ComponentModel.DataAnnotations
                .ValidationException(
                    "Não foi possível identificar o valor financeiro da nota fiscal."
                );
        }

        // ============================================================
        // CONVERTE DECIMAL
        // ============================================================

        // ============================================================
        // CI-022 - CONVERSÃO MONETÁRIA SEGURA
        // ============================================================

        private decimal ConverterParaDecimal(
            string valor,
            CultureInfo cultura)
        {
            if (string.IsNullOrWhiteSpace(valor))
            {
                throw new System.ComponentModel.DataAnnotations
                    .ValidationException(
                        "Valor monetário não identificado."
                    );
            }

            string limpo = valor
                .Replace("R$", "")
                .Trim();

            // Formato brasileiro: 1.250,90 ou 1250,90
            if (Regex.IsMatch(
                limpo,
                @"^(?:\d{1,3}(?:\.\d{3})+|\d+),\d+$"))
            {
                limpo = limpo
                    .Replace(".", "")
                    .Replace(",", ".");
            }

            // Valida o formato numérico normalizado
            if (!Regex.IsMatch(limpo, @"^\d+(?:\.\d+)?$"))
            {
                throw new System.ComponentModel.DataAnnotations
                    .ValidationException(
                        "Formato monetário inválido na nota fiscal."
                    );
            }

            if (decimal.TryParse(
                limpo,
                NumberStyles.AllowDecimalPoint,
                CultureInfo.InvariantCulture,
                out decimal resultado))
            {
                return resultado;
            }

            throw new System.ComponentModel.DataAnnotations
                .ValidationException(
                    "Não foi possível converter o valor monetário."
                );
        }


        // ============================================================
        // CI-023 - Validação dos campos opcionais de inteligência
        // ============================================================

        private static string? ValidarCampoOpcional(
            string? valor,
            int tamanhoMaximo)
        {
            if (string.IsNullOrWhiteSpace(valor))
                return null;

            valor = valor.Trim();

            if (valor.Length > tamanhoMaximo)
                return null;

            return valor;
        }


        // ============================================================
        // CRIA LANÇAMENTO BASE
        // ============================================================

        private Lancamento CriarLancamentoBase(
            string userId)
        {
            return new Lancamento
            {
                UsuarioId = userId,
                Tipo = "despesa",
                Itens = new List<ItemLancamento>()
            };
        }
    }
}
