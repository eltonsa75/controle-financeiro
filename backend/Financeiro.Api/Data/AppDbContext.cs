using Financeiro.Api.Models;
using FinanceiroApi.Models;
using Microsoft.EntityFrameworkCore;

namespace FinanceiroApi.Data
{
    public class AppDbContext : DbContext
    {
        public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

        public DbSet<Lancamento> Lancamentos { get; set; }
        public DbSet<Categoria> Categorias { get; set; }
        public DbSet<ItemLancamento> ItensLancamento { get; set; }
        public DbSet<Estoque> Estoques { get; set; }

        public DbSet<EstoqueMovimentacao> EstoqueMovimentacoes { get; set; }

        // CI-024 - Equivalência de produtos
        public DbSet<EquivalenciaProduto> EquivalenciasProdutos { get; set; }

        // CI-024 - Histórico de decisões de equivalência
        public DbSet<EquivalenciaProdutoHistorico>EquivalenciasProdutosHistorico { get; set; }
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            // 1. Configuração de Categoria
            // 1. Configuração de Categoria
            modelBuilder.Entity<Categoria>(entity =>
            {
                entity.HasKey(e => e.Id);
                entity.Property(e => e.Nome).IsRequired().HasMaxLength(100);
                entity.Property(c => c.UsuarioId).HasMaxLength(128).IsRequired();

                entity.HasMany(c => c.Lancamentos)
                      .WithOne(l => l.CategoriaRef)
                      .HasForeignKey(l => l.CategoriaId)
                      .IsRequired(false)
                      .OnDelete(DeleteBehavior.Restrict);


            });


            // ============================================================
            // CI-024.06.03.06 - Histórico de decisões de equivalência
            // ============================================================

            modelBuilder.Entity<EquivalenciaProdutoHistorico>(entity =>
            {
                entity.ToTable("EquivalenciasProdutosHistorico");

                entity.HasKey(e => e.Id);

                entity.Property(e => e.UsuarioId)
                    .IsRequired()
                    .HasMaxLength(128)
                    .UseCollation("utf8mb4_0900_bin");

                entity.Property(e => e.ChavePar)
                    .IsRequired()
                    .HasMaxLength(64)
                    .UseCollation("utf8mb4_0900_bin");

                entity.Property(e => e.RevisorId)
                    .IsRequired()
                    .HasMaxLength(128)
                    .UseCollation("utf8mb4_0900_bin");

                entity.Property(e => e.Acao)
                    .IsRequired()
                    .HasMaxLength(20)
                    .UseCollation("utf8mb4_0900_bin");

                entity.Property(e => e.StatusAnterior)
                    .HasMaxLength(20)
                    .UseCollation("utf8mb4_0900_bin");

                entity.Property(e => e.StatusNovo)
                    .IsRequired()
                    .HasMaxLength(20)
                    .UseCollation("utf8mb4_0900_bin");

                entity.Property(e => e.MotivoDecisao)
                    .HasMaxLength(500);

                entity.Property(e => e.Referencia)
                    .HasMaxLength(500);

                entity.Property(e => e.IdentificadorA)
                    .IsRequired()
                    .HasMaxLength(115)
                    .UseCollation("utf8mb4_0900_bin");

                entity.Property(e => e.DescricaoA)
                    .IsRequired()
                    .HasMaxLength(255)
                    .UseCollation("utf8mb4_0900_bin");

                entity.Property(e => e.IdentificadorB)
                    .IsRequired()
                    .HasMaxLength(115)
                    .UseCollation("utf8mb4_0900_bin");

                entity.Property(e => e.DescricaoB)
                    .IsRequired()
                    .HasMaxLength(255)
                    .UseCollation("utf8mb4_0900_bin");

                entity.Property(e => e.Metodo)
                    .HasMaxLength(32);

                entity.Property(e => e.VersaoMotor)
                    .HasMaxLength(32);

                entity.Property(e => e.VersaoPolitica)
                    .IsRequired()
                    .HasMaxLength(32);

                entity.Property(e => e.DataEventoUtc)
                    .HasPrecision(6);

                // Relacionamento com isolamento por usuário.
                entity.HasOne(e => e.EquivalenciaProduto)
                    .WithMany()
                    .HasForeignKey(e => new
                    {
                        e.EquivalenciaProdutoId,
                        e.UsuarioId
                    })
                    .HasPrincipalKey(e => new
                    {
                        e.Id,
                        e.UsuarioId
                    })
                    .OnDelete(DeleteBehavior.Restrict);

                // Impede mais de um evento para a mesma versão.
                entity.HasIndex(e => new
                {
                    e.EquivalenciaProdutoId,
                    e.VersaoEquivalencia
                })
                .IsUnique();

                // Otimiza consultas de auditoria por usuário e data.
                entity.HasIndex(e => new
                {
                    e.UsuarioId,
                    e.DataEventoUtc
                });

                // Consulta do histórico pelo par comercial.
                entity.HasIndex(e => new
                {
                    e.UsuarioId,
                    e.ChavePar
                });
            });



            // 2. Configuração de Lancamento
            modelBuilder.Entity<Lancamento>(entity =>
            {
                entity.HasKey(e => e.Id);
                entity.Property(l => l.Valor).HasPrecision(18, 2);
                entity.Property(l => l.Subtotal).HasPrecision(18, 2);
                entity.Property(l => l.Desconto).HasPrecision(18, 2);
                entity.Property(l => l.DataEmissao).IsRequired();
                entity.Property(l => l.DataImportacao).HasDefaultValueSql("CURRENT_TIMESTAMP(6)");
                entity.Property(l => l.UsuarioId).HasMaxLength(128).IsRequired();
                // CI-023 - Identificação do estabelecimento emitente
                entity.Property(l => l.CnpjEmitente)
                      .HasMaxLength(14)
                      .IsRequired(false);

                entity.HasOne(l => l.CategoriaRef)
                      .WithMany(c => c.Lancamentos)
                      .HasForeignKey(l => l.CategoriaId)
                      .IsRequired(false) // <-- ESSENCIAL PARA EVITAR O ERRO DE SEVERED
                      .OnDelete(DeleteBehavior.Restrict);
            });

            // 3. Configuração de ItemLancamento
            modelBuilder.Entity<ItemLancamento>(entity =>
            {
                entity.HasKey(e => e.Id);
                entity.Property(e => e.Preco).HasPrecision(18, 2);
                entity.Property(e => e.Categoria).IsRequired(false).HasMaxLength(100).HasDefaultValue("Geral");
                entity.Property(e => e.Unidade).IsRequired(false).HasMaxLength(50).HasDefaultValue("un");
                entity.Property(e => e.Descricao).IsRequired(false).HasMaxLength(255);
                entity.Property(e => e.UsuarioId).IsRequired().HasMaxLength(128);
                // CI-023 - Precisão do valor total fiscal
                entity.Property(e => e.ValorTotal)
                      .HasPrecision(18, 2)
                      .IsRequired(false);

                // ====================================================
                // CI-023 - Normalização e identificação dos produtos
                // ====================================================

                entity.Property(e => e.DescricaoNormalizada)
                      .HasMaxLength(255)
                      .IsRequired(false);

                entity.Property(e => e.CodigoProduto)
                      .HasMaxLength(100)
                      .IsRequired(false);

                entity.Property(e => e.IdentificadorProduto)
                      .HasMaxLength(115)
                      .IsRequired(false);


                entity.HasOne(i => i.CategoriaRef)
                      .WithMany()
                      .HasForeignKey(i => i.CategoriaId)
                      .IsRequired(false) // <-- ESSENCIAL
                      .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(i => i.Lancamento)
                      .WithMany(l => l.Itens)
                      .HasForeignKey(i => i.LancamentoId)
                      .OnDelete(DeleteBehavior.Cascade);


                // CI-023 / CI-024 - Pesquisa por identificador do produto
                entity.HasIndex(e => new
                {
                    e.UsuarioId,
                    e.IdentificadorProduto
                });

                // CI-023 / CI-024 - Pesquisa por descrição normalizada
                entity.HasIndex(e => new
                {
                    e.UsuarioId,
                    e.DescricaoNormalizada
                });

            });


            // ============================================================
            // CI-024.06.03 - Equivalência de produtos
            // ============================================================

            modelBuilder.Entity<EquivalenciaProduto>(entity =>
            {
                entity.ToTable("EquivalenciasProdutos");

                entity.HasKey(e => e.Id);

                // Chave alternativa da equivalência.
                entity.HasAlternateKey(e => new
                {
                    e.Id,
                    e.UsuarioId
                });

                // Identificação e isolamento por usuário
                entity.Property(e => e.UsuarioId)
                    .IsRequired()
                    .HasMaxLength(128)
                    .UseCollation("utf8mb4_0900_bin");

                // Chave determinística do par de produtos
                entity.Property(e => e.ChavePar)
                    .IsRequired()
                    .HasMaxLength(64)
                    .UseCollation("utf8mb4_0900_bin");

                // Identidade comercial do produto A
                entity.Property(e => e.IdentificadorA)
                    .IsRequired()
                    .HasMaxLength(115)
                    .UseCollation("utf8mb4_0900_bin");

                entity.Property(e => e.DescricaoA)
                    .IsRequired()
                    .HasMaxLength(255)
                    .UseCollation("utf8mb4_0900_bin");

                // Identidade comercial do produto B
                entity.Property(e => e.IdentificadorB)
                    .IsRequired()
                    .HasMaxLength(115)
                    .UseCollation("utf8mb4_0900_bin");

                entity.Property(e => e.DescricaoB)
                    .IsRequired()
                    .HasMaxLength(255)
                    .UseCollation("utf8mb4_0900_bin");

                // Controle do estado da equivalência
                entity.Property(e => e.Status)
                    .IsRequired()
                    .HasMaxLength(20)
                    .UseCollation("utf8mb4_0900_bin");

                // Rastreabilidade da decisão
                entity.Property(e => e.RevisorId)
                    .HasMaxLength(128)
                    .UseCollation("utf8mb4_0900_bin");

                entity.Property(e => e.Referencia)
                    .HasMaxLength(500);

                entity.Property(e => e.Metodo)
                    .HasMaxLength(32);

                entity.Property(e => e.VersaoMotor)
                    .HasMaxLength(32);

                entity.Property(e => e.MotivoDecisao)
                    .HasMaxLength(500);

                // Precisão temporal
                entity.Property(e => e.CriadoEmUtc)
                    .HasPrecision(6);

                entity.Property(e => e.AtualizadoEmUtc)
                    .HasPrecision(6);

                entity.Property(e => e.DataDecisaoUtc)
                    .HasPrecision(6);

                entity.Property(e => e.DataConfirmacaoUtc)
                    .HasPrecision(6);

                // Controle de concorrência otimista
                entity.Property(e => e.Versao)
                    .IsConcurrencyToken();

                // Impede equivalências duplicadas para o mesmo usuário
                entity.HasIndex(e => new
                {
                    e.UsuarioId,
                    e.ChavePar
                })
                .IsUnique();

                // Consulta de equivalências por status
                entity.HasIndex(e => new
                {
                    e.UsuarioId,
                    e.Status
                });

                // Consulta pelo identificador comercial A
                entity.HasIndex(e => new
                {
                    e.UsuarioId,
                    e.IdentificadorA
                });

                // Consulta pelo identificador comercial B
                entity.HasIndex(e => new
                {
                    e.UsuarioId,
                    e.IdentificadorB
                });
            });



            // 4. Configuração de EstoqueMovimentacao
            modelBuilder.Entity<EstoqueMovimentacao>(entity =>
            {
                entity.ToTable("EstoqueMovimentacoes");

                entity.HasKey(e => e.Id);

                entity.Property(e => e.UsuarioId)
                      .IsRequired()
                      .HasMaxLength(255);

                entity.Property(e => e.Tipo)
                      .IsRequired()
                      .HasMaxLength(20);

                entity.Property(e => e.Origem)
                      .IsRequired()
                      .HasMaxLength(30);


                entity.Property(e => e.Quantidade)
                      .HasPrecision(12, 3);

                entity.Property(e => e.QuantidadeAnterior)
                      .HasPrecision(12, 3);

                entity.Property(e => e.QuantidadePosterior)
                      .HasPrecision(12, 3);


                entity.Property(e => e.DataMovimentacao)
                      .IsRequired();

                entity.Property(e => e.Observacao)
                      .HasMaxLength(500);

                // Cada movimentação pertence a um produto
                entity.HasOne(e => e.Estoque)
                      .WithMany()
                      .HasForeignKey(e => e.EstoqueId)
                      .OnDelete(DeleteBehavior.Restrict);

                // Índices para melhorar as consultas do histórico
                entity.HasIndex(e => e.EstoqueId);

                entity.HasIndex(e => new
                {
                    e.UsuarioId,
                    e.DataMovimentacao
                });
            });


            // Segurança — comparação exata dos identificadores Firebase
            const string collationUsuarioId = "utf8mb4_0900_bin";

            modelBuilder.Entity<Categoria>()
                .Property(e => e.UsuarioId)
                .UseCollation(collationUsuarioId);

            modelBuilder.Entity<Lancamento>()
                .Property(e => e.UsuarioId)
                .UseCollation(collationUsuarioId);

            modelBuilder.Entity<ItemLancamento>()
                .Property(e => e.UsuarioId)
                .UseCollation(collationUsuarioId);

            modelBuilder.Entity<Estoque>()
                .Property(e => e.UsuarioId)
                .UseCollation(collationUsuarioId);

            modelBuilder.Entity<EstoqueMovimentacao>()
                .Property(e => e.UsuarioId)
                .UseCollation(collationUsuarioId);




        }
    }
}