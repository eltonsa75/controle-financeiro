
import {
  Component,
  DestroyRef,
  OnInit,
  inject
} from '@angular/core';

import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { HttpErrorResponse } from '@angular/common/http';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { Observable } from 'rxjs';

import {
  ItemInteligenciaPrecos,
  FiltroInteligenciaPrecos,
  ConsultaItensInteligenciaPrecos,
  EquivalenciaProduto,
  ConsultaEquivalenciasProdutos,
  StatusEquivalencia,
  AcaoEquivalencia,
  ComparacaoPrecos
} from '../../models/inteligencia-precos.model';

import {
  InteligenciaPrecosService
} from '../../services/inteligencia-precos.service';

type Aba = 'historico' | 'equivalencias' | 'comparacao';

@Component({
  selector: 'app-inteligencia-precos',
  standalone: true,
  imports: [CommonModule, FormsModule],
  templateUrl: './inteligencia-precos.component.html',
  styleUrl: './inteligencia-precos.component.css'
})
export class InteligenciaPrecosComponent implements OnInit {

  private readonly service = inject(InteligenciaPrecosService);
  private readonly destroyRef = inject(DestroyRef);

  readonly limiteSelecao = 20;
  readonly tamanhoPagina = 20;

  aba: Aba = 'historico';

  carregando = false;
  erro = '';
  mensagem = '';

  // Histórico

  dataInicio = '';
  dataFimExclusiva = '';
  cnpjEmitente = '';
  identificadorProduto = '';

  private filtroAplicado: FiltroInteligenciaPrecos = {};

  historico: ConsultaItensInteligenciaPrecos | null = null;

  selecionados: ItemInteligenciaPrecos[] = [];
  itemIdReferencia: number | null = null;

  // Equivalências

  filtroStatus: StatusEquivalencia | '' = '';

  equivalencias: ConsultaEquivalenciasProdutos | null = null;

  equivalenciaEmRevisao: EquivalenciaProduto | null = null;
  acaoDecisao: AcaoEquivalencia = 'confirmar';
  motivoDecisao = '';

  // Comparação

  resultado: ComparacaoPrecos | null = null;

  ngOnInit(): void {
    this.buscarHistorico();
  }

  // ======================================================
  // 1. Navegação
  // ======================================================

  abrirAba(aba: Aba): void {
    if (this.carregando) return;

    this.aba = aba;
    this.erro = '';
    this.mensagem = '';

    this.cancelarDecisao();

    if (aba === 'equivalencias') {
      this.carregarEquivalencias(1);
    }
  }

  // ======================================================
  // 2. Histórico de produtos
  // ======================================================

  buscarHistorico(): void {
    if (this.carregando) return;

    this.erro = '';
    this.mensagem = '';

    if (
      Boolean(this.dataInicio) !==
      Boolean(this.dataFimExclusiva)
    ) {
      this.erro = 'Informe as duas datas do período.';
      return;
    }

    if (
      this.dataInicio &&
      this.dataInicio >= this.dataFimExclusiva
    ) {
      this.erro = 'A data final deve ser posterior à inicial.';
      return;
    }

    const cnpj = this.cnpjEmitente.trim();

    if (cnpj && !/^\d{14}$/.test(cnpj)) {
      this.erro = 'Informe um CNPJ com 14 números.';
      return;
    }

    const identificador = this.identificadorProduto.trim();

    this.filtroAplicado = {
      ...(this.dataInicio
        ? { dataInicio: this.dataInicio }
        : {}),
      ...(this.dataFimExclusiva
        ? { dataFimExclusiva: this.dataFimExclusiva }
        : {}),
      ...(cnpj ? { cnpjEmitente: cnpj } : {}),
      ...(identificador
        ? { identificadorProduto: identificador }
        : {})
    };

    this.limparSelecao();
    this.historico = null;

    this.carregarHistorico(1);
  }

  carregarHistorico(pagina: number): void {
    if (this.carregando || pagina < 1) return;

    this.erro = '';

    this.executar(
      this.service.listarItens({
        ...this.filtroAplicado,
        pagina,
        tamanhoPagina: this.tamanhoPagina
      }),
      resposta => {
        this.historico = resposta;

        // Utiliza o período padrão definido pelo backend.
        if (!this.filtroAplicado.dataInicio) {
          this.dataInicio = resposta.dataInicio.slice(0, 10);
          this.dataFimExclusiva =
            resposta.dataFimExclusiva.slice(0, 10);

          this.filtroAplicado = {
            ...this.filtroAplicado,
            dataInicio: this.dataInicio,
            dataFimExclusiva: this.dataFimExclusiva
          };
        }
      }
    );
  }

  limparFiltros(): void {
    if (this.carregando) return;

    this.dataInicio = '';
    this.dataFimExclusiva = '';
    this.cnpjEmitente = '';
    this.identificadorProduto = '';

    this.buscarHistorico();
  }

  // ======================================================
  // 3. Seleção de produtos
  // ======================================================

  estaSelecionado(itemId: number): boolean {
    return this.selecionados.some(
      item => item.itemId === itemId
    );
  }

  podeSelecionar(item: ItemInteligenciaPrecos): boolean {
    if (this.carregando) return false;

    if (this.estaSelecionado(item.itemId)) {
      return true;
    }

    if (!item.identificadorProduto || !item.cnpjEmitente) {
      return false;
    }

    return (
      this.selecionados.length < this.limiteSelecao &&
      !this.selecionados.some(
        selecionado =>
          selecionado.cnpjEmitente === item.cnpjEmitente
      )
    );
  }

  alternarSelecao(item: ItemInteligenciaPrecos): void {
    if (!this.podeSelecionar(item)) return;

    this.erro = '';
    this.mensagem = '';
    this.resultado = null;

    if (this.estaSelecionado(item.itemId)) {
      this.selecionados = this.selecionados.filter(
        selecionado => selecionado.itemId !== item.itemId
      );

      if (this.itemIdReferencia === item.itemId) {
        this.itemIdReferencia =
          this.selecionados[0]?.itemId ?? null;
      }

      return;
    }

    this.selecionados = [...this.selecionados, item];

    if (this.itemIdReferencia === null) {
      this.itemIdReferencia = item.itemId;
    }
  }

  definirReferencia(itemId: number): void {
    if (
      this.carregando ||
      !this.estaSelecionado(itemId)
    ) {
      return;
    }

    this.itemIdReferencia = itemId;
    this.resultado = null;
  }

  limparSelecao(): void {
    if (this.carregando) return;

    this.selecionados = [];
    this.itemIdReferencia = null;
    this.resultado = null;
  }

  get podeCriarEquivalencia(): boolean {
    return (
      !this.carregando &&
      this.selecionados.length === 2
    );
  }

  get podeComparar(): boolean {
    return (
      !this.carregando &&
      this.selecionados.length >= 2 &&
      this.selecionados.length <= this.limiteSelecao &&
      this.itemIdReferencia !== null &&
      this.estaSelecionado(this.itemIdReferencia) &&
      this.selecionados.every(
        item => item.possuiRastreabilidadeFiscal
      )
    );
  }

  // ======================================================
  // 4. Gerenciamento de equivalências
  // ======================================================

  carregarEquivalencias(
    pagina = 1,
    preservarMensagem = false
  ): void {
    if (this.carregando || pagina < 1) return;

    if (!preservarMensagem) {
      this.erro = '';
      this.mensagem = '';
    }

    this.cancelarDecisao();
    this.equivalencias = null;

    this.executar(
      this.service.listarEquivalencias({
        ...(this.filtroStatus
          ? { status: this.filtroStatus }
          : {}),
        pagina,
        tamanhoPagina: this.tamanhoPagina
      }),
      resposta => {
        this.equivalencias = resposta;
      }
    );
  }

  criarEquivalencia(): void {
    if (!this.podeCriarEquivalencia) return;

    const [itemA, itemB] = this.selecionados;

    this.erro = '';
    this.mensagem = '';
    this.resultado = null;

    this.executar(
      this.service.criarEquivalencia({
        itemIdA: itemA.itemId,
        itemIdB: itemB.itemId
      }),
      resposta => {
        if (!resposta.sucesso) {
          this.erro = 'Não foi possível criar a equivalência.';
          return;
        }

        this.aba = 'equivalencias';
        this.filtroStatus = 'pendente';

        this.mensagem =
          'Equivalência criada e aguardando revisão manual.';

        this.carregarEquivalencias(1, true);
      },
      erro => {
        if (erro.status === 409) {
          this.aba = 'equivalencias';
          this.filtroStatus = '';
          this.carregarEquivalencias(1, true);
        }
      }
    );
  }

  iniciarDecisao(
    equivalencia: EquivalenciaProduto,
    acao: AcaoEquivalencia
  ): void {
    if (this.carregando) return;

    const permitida =
      (equivalencia.status === 'pendente' &&
        (acao === 'confirmar' || acao === 'rejeitar')) ||
      (equivalencia.status === 'confirmada' &&
        acao === 'revogar');

    if (!permitida) return;

    this.erro = '';
    this.mensagem = '';

    this.equivalenciaEmRevisao = equivalencia;
    this.acaoDecisao = acao;
    this.motivoDecisao = '';
  }

  cancelarDecisao(): void {
    if (this.carregando) return;

    this.equivalenciaEmRevisao = null;
    this.motivoDecisao = '';
  }

  get podeRegistrarDecisao(): boolean {
    const motivo = this.motivoDecisao.trim();

    return (
      !this.carregando &&
      this.equivalenciaEmRevisao !== null &&
      motivo.length <= 500 &&
      (this.acaoDecisao === 'confirmar' ||
        motivo.length > 0)
    );
  }

  registrarDecisao(): void {
    const equivalencia = this.equivalenciaEmRevisao;

    if (!equivalencia || !this.podeRegistrarDecisao) {
      return;
    }

    this.erro = '';
    this.mensagem = '';
    this.resultado = null;

    this.executar(
      this.service.registrarDecisao(equivalencia.id, {
        versaoEsperada: equivalencia.versao,
        acao: this.acaoDecisao,
        motivoDecisao: this.motivoDecisao.trim() || null
      }),
      resposta => {
        if (!resposta.sucesso) {
          this.erro = 'A decisão não foi registrada.';
          return;
        }

        this.cancelarDecisao();
        this.mensagem = 'Decisão registrada com sucesso.';

        this.carregarEquivalencias(1, true);
      },
      erro => {
        if (erro.status === 409) {
          this.cancelarDecisao();
          this.carregarEquivalencias(1, true);
        }
      }
    );
  }

  // ======================================================
  // 5. Comparação e economia potencial
  // ======================================================

  comparar(): void {
    const referencia = this.itemIdReferencia;

    if (!this.podeComparar || referencia === null) {
      return;
    }

    this.aba = 'comparacao';
    this.resultado = null;
    this.erro = '';
    this.mensagem = '';

    this.executar(
      this.service.analisarComparacao({
        itemIdReferencia: referencia,
        itensIds: this.selecionados.map(item => item.itemId)
      }),
      resposta => {
        this.resultado = resposta;
      }
    );
  }

  // ======================================================
  // 6. Formatação para apresentação
  // ======================================================

  formatarMoeda(valor: string | null): string {
    if (valor === null || valor.trim() === '') return '—';

    const numero = Number(valor);

    if (!Number.isFinite(numero)) return '—';

    return new Intl.NumberFormat('pt-BR', {
      style: 'currency',
      currency: 'BRL'
    }).format(numero);
  }

  formatarNumero(valor: string | null): string {
    if (valor === null || valor.trim() === '') return '—';

    const numero = Number(valor);

    if (!Number.isFinite(numero)) return '—';

    return new Intl.NumberFormat('pt-BR', {
      maximumFractionDigits: 3
    }).format(numero);
  }

  rotuloStatus(status: StatusEquivalencia): string {
    const rotulos: Record<StatusEquivalencia, string> = {
      pendente: 'Pendente',
      confirmada: 'Confirmada',
      rejeitada: 'Rejeitada',
      revogada: 'Revogada'
    };

    return rotulos[status] ?? 'Desconhecido';
  }

  // ======================================================
  // 7. HTTP e tratamento de erros
  // ======================================================

  private executar<T>(
    requisicao: Observable<T>,
    sucesso: (resposta: T) => void,
    falha?: (erro: HttpErrorResponse) => void
  ): void {
    if (this.carregando) return;

    this.carregando = true;

    requisicao
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: resposta => {
          this.carregando = false;
          sucesso(resposta);
        },
        error: (erro: HttpErrorResponse) => {
          this.carregando = false;
          this.erro = this.traduzirErro(erro.status);
          falha?.(erro);
        }
      });
  }

  private traduzirErro(status: number): string {
    switch (status) {
      case 0:
        return 'Não foi possível conectar ao servidor.';
      case 400:
        return 'Revise os dados informados.';
      case 401:
        return 'Sessão inválida ou expirada. Entre novamente.';
      case 403:
        return 'Você não possui permissão para esta operação.';
      case 404:
        return 'Registro não localizado ou indisponível.';
      case 409:
        return 'Existe um conflito com o estado atual dos registros. Revise a lista antes de continuar.';
      case 422:
        return 'Os registros ou filtros não atendem aos critérios da operação. Revise o período, os dados fiscais e as equivalências.';
      case 429:
        return 'Muitas solicitações. Aguarde e tente novamente.';
      case 503:
        return 'Serviço temporariamente indisponível.';
      default:
        return 'Não foi possível concluir a operação.';
    }
  }
}
