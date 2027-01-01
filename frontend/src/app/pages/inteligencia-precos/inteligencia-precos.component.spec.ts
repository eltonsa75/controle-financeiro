
import {
  ComponentFixture,
  TestBed
} from '@angular/core/testing';

import { HttpErrorResponse } from '@angular/common/http';
import { of, Subject, throwError } from 'rxjs';

import {
  InteligenciaPrecosComponent
} from './inteligencia-precos.component';

import {
  InteligenciaPrecosService
} from '../../services/inteligencia-precos.service';

import {
  ItemInteligenciaPrecos,
  ConsultaItensInteligenciaPrecos,
  EquivalenciaProduto,
  ConsultaEquivalenciasProdutos,
  ResultadoEquivalencia,
  ComparacaoPrecos
} from '../../models/inteligencia-precos.model';

describe('InteligenciaPrecosComponent', () => {

  let component: InteligenciaPrecosComponent;
  let fixture: ComponentFixture<InteligenciaPrecosComponent>;

  let service: jasmine.SpyObj<InteligenciaPrecosService>;

  // ======================================================
  // 1. Dados fictícios para testes
  // ======================================================

  function criarItem(
    id: number,
    cnpj: string,
    rastreabilidade = true
  ): ItemInteligenciaPrecos {

    return {
      itemId: id,
      lancamentoId: id + 100,

      descricao: 'ARROZ KICALDO 5KG',
      descricaoNormalizada: 'ARROZ KICALDO 5KG',

      identificadorProduto: `${cnpj}:00123`,

      estabelecimento: `MERCADO ${id}`,
      cnpjEmitente: cnpj,

      dataEmissao: '2026-12-29T10:00:00',

      quantidade: '1',
      unidade: 'un',

      precoUnitario: id === 1 ? '29.90' : '24.90',
      valorTotal: id === 1 ? '29.90' : '24.90',

      possuiRastreabilidadeFiscal: rastreabilidade
    };
  }

  const itemA = criarItem(1, '11222333000181');
  const itemB = criarItem(2, '12345678000195');

  function criarHistorico(
    itens = [itemA, itemB]
  ): ConsultaItensInteligenciaPrecos {

    return {
      status: 'ok',
      dataInicio: '2026-12-01',
      dataFimExclusiva: '2027-01-02',

      pagina: 1,
      tamanhoPagina: 20,
      totalRegistros: itens.length,
      totalPaginas: 1,

      itens
    };
  }

  function criarEquivalencia(
    status: EquivalenciaProduto['status'] = 'pendente'
  ): EquivalenciaProduto {

    return {
      // ID propositalmente superior ao limite seguro
      // de representação inteira do JavaScript.
      id: '9007199254740993',

      itemIdA: itemA.itemId,
      identificadorA: itemA.identificadorProduto!,
      descricaoA: itemA.descricao!,

      itemIdB: itemB.itemId,
      identificadorB: itemB.identificadorProduto!,
      descricaoB: itemB.descricao!,

      status,
      versao: '2',

      criadoEmUtc: '2026-12-29T12:00:00Z',
      atualizadoEmUtc: '2026-12-29T15:00:00Z',

      dataConfirmacaoUtc:
        status === 'confirmada'
          ? '2026-12-29T15:00:00Z'
          : null
    };
  }

  function criarListaEquivalencias():
    ConsultaEquivalenciasProdutos {

    return {
      status: 'ok',
      pagina: 1,
      tamanhoPagina: 20,
      totalRegistros: 1,
      totalPaginas: 1,

      equivalencias: [criarEquivalencia()]
    };
  }

  function criarResultadoEquivalencia(
    status: EquivalenciaProduto['status']
  ): ResultadoEquivalencia {

    return {
      sucesso: true,
      status: 'ok',
      motivo: null,

      equivalenciaId: '9007199254740993',
      statusEquivalencia: status,
      versao: '3'
    };
  }

  function criarComparacao(): ComparacaoPrecos {

    return {
      status: 'classificado',

      itemIdReferencia: 1,
      dataReferencia: '2026-12-30',

      rankingDisponivel: true,
      economiaDisponivel: true,
      precoAtualConfirmado: false,

      totalEstabelecimentos: 2,
      totalComparacoes: 1,

      unidadeBase: 'kg',
      dimensao: 'massa',

      ranking: [
        {
          posicao: 1,
          itemId: 2,

          cnpjEmitente: itemB.cnpjEmitente!,
          estabelecimento: 'MERCADO B',
          descricao: itemB.descricao,

          dataEmissao: itemB.dataEmissao,
          precoPadronizado: '4.98',

          unidadeBase: 'kg',
          dimensao: 'massa',
          idadePrecoDias: 1
        },
        {
          posicao: 2,
          itemId: 1,

          cnpjEmitente: itemA.cnpjEmitente!,
          estabelecimento: 'MERCADO A',
          descricao: itemA.descricao,

          dataEmissao: itemA.dataEmissao,
          precoPadronizado: '5.98',

          unidadeBase: 'kg',
          dimensao: 'massa',
          idadePrecoDias: 1
        }
      ],

      economia: {
        status: 'economia_identificada',

        itemIdReferencia: 1,
        itemIdAlternativo: 2,

        estabelecimentoReferencia: 'MERCADO A',
        estabelecimentoAlternativo: 'MERCADO B',

        quantidadeBase: '5.000',
        unidadeBase: 'kg',

        precoReferencia: '5.98',
        precoAlternativo: '4.98',

        valorCompraReferencia: '29.90',
        valorCompraEstimado: '24.90',

        diferencaFinanceira: '5.00',
        economiaPotencial: '5.00',
        economiaPercentual: '16.72',
        custoAdicional: '0.00',

        possuiEconomia: true
      },

      motivos: [],

      limitacoes: [
        'precos_historicos_observados',
        'disponibilidade_nao_verificada',
        'descontos_globais_nao_considerados'
      ]
    };
  }

  function selecionarDoisProdutos(): void {
    component.alternarSelecao(itemA);
    component.alternarSelecao(itemB);
  }

  // ======================================================
  // 2. Configuração
  // ======================================================

  beforeEach(async () => {

    service = jasmine.createSpyObj<InteligenciaPrecosService>(
      'InteligenciaPrecosService',
      [
        'listarItens',
        'listarEquivalencias',
        'criarEquivalencia',
        'registrarDecisao',
        'analisarComparacao'
      ]
    );

    service.listarItens.and.returnValue(
      of(criarHistorico())
    );

    service.listarEquivalencias.and.returnValue(
      of(criarListaEquivalencias())
    );

    service.criarEquivalencia.and.returnValue(
      of(criarResultadoEquivalencia('pendente'))
    );

    service.registrarDecisao.and.returnValue(
      of(criarResultadoEquivalencia('confirmada'))
    );

    service.analisarComparacao.and.returnValue(
      of(criarComparacao())
    );

    await TestBed.configureTestingModule({
      imports: [InteligenciaPrecosComponent],

      providers: [
        {
          provide: InteligenciaPrecosService,
          useValue: service
        }
      ]
    }).compileComponents();

    fixture = TestBed.createComponent(
      InteligenciaPrecosComponent
    );

    component = fixture.componentInstance;

    fixture.detectChanges();
  });

  // ======================================================
  // 3. Histórico
  // ======================================================

  it('deve criar o componente', () => {
    expect(component).toBeTruthy();
  });

  it('deve consultar o histórico ao inicializar', () => {

    expect(service.listarItens)
      .toHaveBeenCalledOnceWith({
        pagina: 1,
        tamanhoPagina: 20
      });

    expect(component.historico?.totalRegistros).toBe(2);
  });

  it('deve utilizar o período retornado pelo backend', () => {

    expect(component.dataInicio).toBe('2026-12-01');
    expect(component.dataFimExclusiva).toBe('2027-01-02');
  });

  it('deve manter o período durante a paginação', () => {

    component.carregarHistorico(2);

    expect(service.listarItens)
      .toHaveBeenCalledWith({
        dataInicio: '2026-12-01',
        dataFimExclusiva: '2027-01-02',
        pagina: 2,
        tamanhoPagina: 20
      });
  });

  it('deve bloquear período incompleto', () => {

    service.listarItens.calls.reset();

    component.dataInicio = '2026-12-01';
    component.dataFimExclusiva = '';

    component.buscarHistorico();

    expect(component.erro).toContain('duas datas');

    expect(service.listarItens).not.toHaveBeenCalled();
  });

  it('deve bloquear período inválido', () => {

    service.listarItens.calls.reset();

    component.dataInicio = '2026-12-30';
    component.dataFimExclusiva = '2026-12-01';

    component.buscarHistorico();

    expect(component.erro).toContain('posterior');

    expect(service.listarItens).not.toHaveBeenCalled();
  });

  it('deve limpar a seleção ao aplicar novos filtros', () => {

    selecionarDoisProdutos();

    component.buscarHistorico();

    expect(component.selecionados.length).toBe(0);
    expect(component.itemIdReferencia).toBeNull();
    expect(component.resultado).toBeNull();
  });

  // ======================================================
  // 4. Seleção de produtos
  // ======================================================

  it('deve definir o primeiro produto como referência', () => {

    component.alternarSelecao(itemA);

    expect(component.selecionados.length).toBe(1);
    expect(component.itemIdReferencia).toBe(1);
  });

  it('deve permitir alterar o produto de referência', () => {

    selecionarDoisProdutos();

    component.definirReferencia(2);

    expect(component.itemIdReferencia).toBe(2);
  });

  it('deve atualizar a referência após remover o item atual', () => {

    selecionarDoisProdutos();

    component.alternarSelecao(itemA);

    expect(component.itemIdReferencia).toBe(2);
    expect(component.selecionados.length).toBe(1);
  });

  it('deve bloquear dois registros do mesmo estabelecimento', () => {

    component.alternarSelecao(itemA);

    const outroItem = criarItem(
      3,
      itemA.cnpjEmitente!
    );

    component.alternarSelecao(outroItem);

    expect(component.selecionados.length).toBe(1);
  });

  it('deve bloquear produto sem identificador', () => {

    const produto = {
      ...itemA,
      identificadorProduto: null
    };

    component.alternarSelecao(produto);

    expect(component.selecionados.length).toBe(0);
  });

  it('deve limitar a seleção a vinte registros', () => {

    for (let i = 1; i <= 21; i++) {

      component.alternarSelecao(
        criarItem(
          i,
          String(10000000000000 + i)
        )
      );
    }

    expect(component.selecionados.length).toBe(20);
  });

  it('deve bloquear comparação sem rastreabilidade fiscal', () => {

    component.alternarSelecao(itemA);

    component.alternarSelecao({
      ...itemB,
      possuiRastreabilidadeFiscal: false
    });

    expect(component.podeComparar).toBeFalse();

    component.comparar();

    expect(service.analisarComparacao)
      .not.toHaveBeenCalled();
  });

  // ======================================================
  // 5. Comparação
  // ======================================================

  it('deve bloquear comparação com apenas um produto', () => {

    component.alternarSelecao(itemA);

    component.comparar();

    expect(service.analisarComparacao)
      .not.toHaveBeenCalled();
  });

  it('deve enviar somente IDs e referência ao backend', () => {

    selecionarDoisProdutos();

    component.comparar();

    expect(service.analisarComparacao)
      .toHaveBeenCalledOnceWith({
        itemIdReferencia: 1,
        itensIds: [1, 2]
      });

    expect(component.aba).toBe('comparacao');

    expect(component.resultado?.economia?.economiaPotencial)
      .toBe('5.00');

    expect(component.resultado?.precoAtualConfirmado)
      .toBeFalse();
  });

  it('deve invalidar o resultado ao trocar a referência', () => {

    selecionarDoisProdutos();

    component.comparar();

    expect(component.resultado).not.toBeNull();

    component.definirReferencia(2);

    expect(component.resultado).toBeNull();
  });

  it('deve bloquear requisições simultâneas', () => {

    const resposta = new Subject<ComparacaoPrecos>();

    service.analisarComparacao.and.returnValue(resposta);

    selecionarDoisProdutos();

    component.comparar();
    component.comparar();

    expect(service.analisarComparacao.calls.count()).toBe(1);

    expect(component.carregando).toBeTrue();

    resposta.next(criarComparacao());
    resposta.complete();

    expect(component.carregando).toBeFalse();
  });

  it('deve ocultar ranking e economia indisponíveis', () => {

    const resposta = {
      ...criarComparacao(),

      status: 'revisao',
      rankingDisponivel: false,
      economiaDisponivel: false
    };

    service.analisarComparacao.and.returnValue(
      of(resposta)
    );

    selecionarDoisProdutos();

    component.comparar();

    fixture.detectChanges();

    const html = fixture.nativeElement as HTMLElement;

    expect(
      html.querySelector('.resumo-economia')
    ).toBeNull();

    expect(
      html.querySelector('.posicao')
    ).toBeNull();

    expect(html.textContent)
      .toContain('não disponibilizou todos os resultados');
  });

  // ======================================================
  // 6. Equivalências e revisão manual
  // ======================================================

  it('deve consultar equivalências com filtro de status', () => {

    component.filtroStatus = 'pendente';

    component.carregarEquivalencias(1);

    expect(service.listarEquivalencias)
      .toHaveBeenCalledOnceWith({
        status: 'pendente',
        pagina: 1,
        tamanhoPagina: 20
      });
  });

  it('deve criar equivalência sem confirmação automática', () => {

    selecionarDoisProdutos();

    component.criarEquivalencia();

    expect(service.criarEquivalencia)
      .toHaveBeenCalledOnceWith({
        itemIdA: 1,
        itemIdB: 2
      });

    expect(service.registrarDecisao)
      .not.toHaveBeenCalled();

    expect(component.aba).toBe('equivalencias');
    expect(component.filtroStatus).toBe('pendente');
  });

  it('deve bloquear criação de equivalência com três produtos', () => {

    selecionarDoisProdutos();

    component.alternarSelecao(
      criarItem(3, '04252011000110')
    );

    component.criarEquivalencia();

    expect(service.criarEquivalencia)
      .not.toHaveBeenCalled();
  });

  it('deve exigir revisão explícita antes de confirmar', () => {

    component.iniciarDecisao(
      criarEquivalencia(),
      'confirmar'
    );

    expect(service.registrarDecisao)
      .not.toHaveBeenCalled();

    expect(component.equivalenciaEmRevisao)
      .not.toBeNull();
  });

  it('deve preservar ID e versão como strings', () => {

    component.iniciarDecisao(
      criarEquivalencia(),
      'confirmar'
    );

    component.registrarDecisao();

    expect(service.registrarDecisao)
      .toHaveBeenCalledOnceWith(
        '9007199254740993',
        {
          versaoEsperada: '2',
          acao: 'confirmar',
          motivoDecisao: null
        }
      );
  });

  it('deve exigir justificativa para rejeitar', () => {

    component.iniciarDecisao(
      criarEquivalencia(),
      'rejeitar'
    );

    component.motivoDecisao = '   ';

    component.registrarDecisao();

    expect(service.registrarDecisao)
      .not.toHaveBeenCalled();

    expect(component.podeRegistrarDecisao).toBeFalse();
  });

  it('deve exigir justificativa para revogar', () => {

    component.iniciarDecisao(
      criarEquivalencia('confirmada'),
      'revogar'
    );

    expect(component.podeRegistrarDecisao).toBeFalse();

    component.motivoDecisao = 'Produtos incompatíveis';

    expect(component.podeRegistrarDecisao).toBeTrue();

    component.registrarDecisao();

    expect(service.registrarDecisao)
      .toHaveBeenCalledOnceWith(
        '9007199254740993',
        {
          versaoEsperada: '2',
          acao: 'revogar',
          motivoDecisao: 'Produtos incompatíveis'
        }
      );
  });

  it('deve bloquear transição de status inválida', () => {

    component.iniciarDecisao(
      criarEquivalencia('revogada'),
      'confirmar'
    );

    expect(component.equivalenciaEmRevisao).toBeNull();

    component.registrarDecisao();

    expect(service.registrarDecisao)
      .not.toHaveBeenCalled();
  });

  it('deve atualizar equivalências após conflito sem repetir decisão', () => {

    service.registrarDecisao.and.returnValue(
      throwError(() => new HttpErrorResponse({
        status: 409
      }))
    );

    component.iniciarDecisao(
      criarEquivalencia(),
      'confirmar'
    );

    component.registrarDecisao();

    expect(service.registrarDecisao.calls.count()).toBe(1);

    expect(service.listarEquivalencias)
      .toHaveBeenCalled();

    expect(component.equivalenciaEmRevisao).toBeNull();

    expect(component.erro).toContain('conflito');
  });

  // ======================================================
  // 7. Segurança e indisponibilidade
  // ======================================================

  it('deve tratar sessão inválida sem expor detalhes internos', () => {

    service.listarItens.and.returnValue(
      throwError(() => new HttpErrorResponse({
        status: 401,
        error: {
          motivo: 'detalhe_interno_ficticio'
        }
      }))
    );

    component.buscarHistorico();

    expect(component.erro).toContain('Sessão inválida');

    expect(component.erro)
      .not.toContain('detalhe_interno_ficticio');

    expect(component.carregando).toBeFalse();
  });

  it('deve tratar revisão obrigatória retornada pela API', () => {

    service.analisarComparacao.and.returnValue(
      throwError(() => new HttpErrorResponse({
        status: 422
      }))
    );

    selecionarDoisProdutos();

    component.comparar();

    expect(component.resultado).toBeNull();

    expect(component.erro).toContain('critérios');
  });

  it('deve tratar indisponibilidade do motor', () => {

    service.analisarComparacao.and.returnValue(
      throwError(() => new HttpErrorResponse({
        status: 503
      }))
    );

    selecionarDoisProdutos();

    component.comparar();

    expect(component.resultado).toBeNull();

    expect(component.erro)
      .toContain('temporariamente indisponível');

    expect(component.carregando).toBeFalse();
  });

});
