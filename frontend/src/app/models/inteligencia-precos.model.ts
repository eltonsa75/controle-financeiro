// ========================================================
// CI-024.07.03 - Inteligência de preços
// Contratos públicos da API .NET
// ========================================================

// 1. Histórico de produtos

export interface ItemInteligenciaPrecos {
  itemId: number;
  lancamentoId: number;

  descricao: string | null;
  descricaoNormalizada: string | null;
  identificadorProduto: string | null;

  estabelecimento: string | null;
  cnpjEmitente: string | null;
  dataEmissao: string;

  quantidade: string | null;
  unidade: string | null;

  precoUnitario: string;
  valorTotal: string | null;

  possuiRastreabilidadeFiscal: boolean;
}

export interface FiltroInteligenciaPrecos {
  dataInicio?: string;
  dataFimExclusiva?: string;
  cnpjEmitente?: string;
  identificadorProduto?: string;
  pagina?: number;
  tamanhoPagina?: number;
}

export interface ConsultaItensInteligenciaPrecos {
  status: string;
  dataInicio: string;
  dataFimExclusiva: string;

  pagina: number;
  tamanhoPagina: number;
  totalRegistros: number;
  totalPaginas: number;

  itens: ItemInteligenciaPrecos[];
}

// 2. Equivalência de produtos

export type StatusEquivalencia =
  | 'pendente'
  | 'confirmada'
  | 'rejeitada'
  | 'revogada';

export type AcaoEquivalencia =
  | 'confirmar'
  | 'rejeitar'
  | 'revogar';

export interface EquivalenciaProduto {
  id: string;

  itemIdA: number;
  identificadorA: string;
  descricaoA: string;

  itemIdB: number;
  identificadorB: string;
  descricaoB: string;

  status: StatusEquivalencia;
  versao: string;

  criadoEmUtc: string;
  atualizadoEmUtc: string;
  dataConfirmacaoUtc: string | null;
}

export interface FiltroEquivalencias {
  status?: StatusEquivalencia;
  pagina?: number;
  tamanhoPagina?: number;
}

export interface ConsultaEquivalenciasProdutos {
  status: string;
  pagina: number;
  tamanhoPagina: number;
  totalRegistros: number;
  totalPaginas: number;

  equivalencias: EquivalenciaProduto[];
}

export interface CriarEquivalenciaProduto {
  itemIdA: number;
  itemIdB: number;
}

export interface DecisaoEquivalenciaProduto {
  versaoEsperada: string;
  acao: AcaoEquivalencia;
  motivoDecisao?: string | null;
}

export interface ResultadoEquivalencia {
  sucesso: boolean;
  status: string;
  motivo: string | null;

  equivalenciaId: string | null;
  statusEquivalencia: StatusEquivalencia | null;
  versao: string | null;
}

// 3. Comparação de preços

export interface ConsultaComparacaoPrecos {
  itemIdReferencia: number;
  itensIds: number[];
}

export interface RankingPreco {
  posicao: number;
  itemId: number;

  cnpjEmitente: string;
  estabelecimento: string | null;
  descricao: string | null;

  dataEmissao: string;
  precoPadronizado: string;

  unidadeBase: string;
  dimensao: string;
  idadePrecoDias: number;
}

// 4. Economia potencial

export interface EconomiaPotencial {
  status: string;

  itemIdReferencia: number;
  itemIdAlternativo: number;

  estabelecimentoReferencia: string | null;
  estabelecimentoAlternativo: string | null;

  quantidadeBase: string;
  unidadeBase: string;

  precoReferencia: string;
  precoAlternativo: string;

  valorCompraReferencia: string;
  valorCompraEstimado: string;

  diferencaFinanceira: string;
  economiaPotencial: string;
  economiaPercentual: string;
  custoAdicional: string;

  possuiEconomia: boolean;
}

export interface ComparacaoPrecos {
  status: string;

  itemIdReferencia: number;
  dataReferencia: string | null;

  rankingDisponivel: boolean;
  economiaDisponivel: boolean;
  precoAtualConfirmado: boolean;

  totalEstabelecimentos: number;
  totalComparacoes: number;

  unidadeBase: string | null;
  dimensao: string | null;

  ranking: RankingPreco[];

  economia: EconomiaPotencial | null;

  motivos: string[];
  limitacoes: string[];
}

// 5. Retornos públicos de erro

export interface ErroInteligenciaPrecos {
  sucesso?: boolean;
  status?: string;
  motivo?: string | null;

  equivalenciaId?: string | null;
  statusEquivalencia?: StatusEquivalencia | null;
  versao?: string | null;
}