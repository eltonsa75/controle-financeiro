import { Component, OnInit } from '@angular/core';
import { CommonModule } from '@angular/common';
import { ReactiveFormsModule, FormBuilder, FormGroup, Validators } from '@angular/forms';
import { EstoqueService, ItemEstoque } from '../../services/estoque.service';
import { CategoriaService } from '../../services/services/categoria.service';
import Swal from 'sweetalert2';

declare var bootstrap: any;

@Component({
  selector: 'app-estoque',
  standalone: true,
  imports: [CommonModule, ReactiveFormsModule],
  templateUrl: './estoque.component.html',
  styleUrl: './estoque.component.css'
})
export class EstoqueComponent implements OnInit {
  itens: ItemEstoque[] = [];
  itensFiltrados: ItemEstoque[] = [];
  categorias: any[] = [];
  formEstoque: FormGroup;

  filtroTexto: string = '';
  filtroStatus: 'todos' | 'baixo' | 'faltando' | 'abastecido' = 'todos';

  totalItens: number = 0;
  totalBaixo: number = 0;
  totalFaltando: number = 0;
  totalAbastecidos: number = 0;

  paginaAtual: number = 1;
  itensPorPagina: number = 12;

  constructor(
    private fb: FormBuilder,
    private estoqueService: EstoqueService,
    private categoriaService: CategoriaService
  ) {
    this.formEstoque = this.fb.group({
      id: [null],
      nome: ['', [Validators.required, Validators.maxLength(100)]],
      quantidadeAtual: [0, [Validators.required, Validators.min(0)]],
      quantidadeMinima: [1, [Validators.required, Validators.min(0)]],
      unidadeMedida: ['un', Validators.required],
      categoriaId: ['', Validators.required]
    });
  }

  ngOnInit(): void {
    this.carregarEstoque();
    this.carregarCategorias();
  }

  carregarEstoque(): void {
    this.estoqueService.listar().subscribe({
      next: (dados) => { this.itens = dados; this.calcularMétricas(); this.aplicarFiltros(); },
      error: (err) => console.error('Erro ao listar:', err)
    });
  }

  carregarCategorias(): void {
    this.categoriaService.listarTodas().subscribe({
      next: (dados) => this.categorias = dados
    });
  }

  getStatus(item: any): string {
  if (item.quantidadeAtual <= 0) {
    return 'Faltando';
  }

  if (item.quantidadeAtual <= item.quantidadeMinima) {
    return 'Estoque baixo';
  }

  return 'Disponível';
}

  calcularMétricas(): void {
    this.totalItens = this.itens.length;
    this.totalFaltando = this.itens.filter(i => i.quantidadeAtual <= 0).length;
    this.totalBaixo = this.itens.filter(i =>
      i.quantidadeAtual > 0 && i.quantidadeAtual <= i.quantidadeMinima
    ).length;
    this.totalAbastecidos = this.itens.filter(i =>
      i.quantidadeAtual > i.quantidadeMinima
    ).length;
  }

  aplicarFiltros(): void {
    const busca = this.filtroTexto.trim().toLowerCase();
    this.itensFiltrados = this.itens.filter(item => {
      const bateTexto = item.nome.toLowerCase().includes(busca);
      if (!bateTexto) return false;
      switch (this.filtroStatus) {
        case 'faltando': return item.quantidadeAtual <= 0;
        case 'baixo': return item.quantidadeAtual > 0 &&
          item.quantidadeAtual <= item.quantidadeMinima;
        case 'abastecido': return item.quantidadeAtual > item.quantidadeMinima;
        default: return true;
      }
    });
    if (this.paginaAtual > this.totalPaginas) {
      this.paginaAtual = this.totalPaginas;
    }
  }

  alterarFiltroStatus(status: 'todos' | 'baixo' | 'faltando' | 'abastecido'): void {
    this.filtroStatus = status;
    this.paginaAtual = 1;
    this.aplicarFiltros();
  }

  aoDigitarBusca(event: Event): void {
    this.filtroTexto = (event.target as HTMLInputElement).value;
    this.paginaAtual = 1;
    this.aplicarFiltros();
  }

  isItemCritico(item: ItemEstoque): boolean {
    return item.quantidadeAtual <= item.quantidadeMinima;
  }

  ajustarQtd(item: ItemEstoque, valor: number): void {

  // CI-022 - Ajuste conforme a unidade de medida
  const unidade = (item.unidadeMedida || '')
    .trim()
    .toLowerCase();

  const incremento =
    unidade === 'kg' || unidade === 'lt'
      ? 0.100
      : 1;

  const quantidadeAjuste = Number(
    (valor * incremento).toFixed(3)
  );

  this.estoqueService
    .ajustarQuantidade(item.id, quantidadeAjuste)
    .subscribe({
      next: () => {
        this.carregarEstoque();
      },
      error: (err) => {
        Swal.fire({
          icon: 'error',
          title: 'Erro ao ajustar estoque',
          text: err.error?.mensagem ||
            'Não foi possível atualizar a quantidade.'
        });
      }
    });
}

  // ============================================================
  // CI-022 - CADASTRO E EDIÇÃO SEGURA DO ESTOQUE
  // ============================================================

  abrirModalNovoItem(): void {

    // Habilita os campos para um novo cadastro
    this.formEstoque.get('unidadeMedida')?.enable();
    this.formEstoque.get('quantidadeAtual')?.enable();

    this.formEstoque.reset({
      id: null,
      nome: '',
      quantidadeAtual: 0,
      quantidadeMinima: 1,
      unidadeMedida: 'un',
      categoriaId: ''
    });

    this.exibirModalBootstrap();
  }

  editar(item: ItemEstoque): void {

    this.formEstoque.reset();
    this.formEstoque.patchValue(item);

    // Protege os campos controlados pelo estoque
    this.formEstoque.get('unidadeMedida')?.disable();
    this.formEstoque.get('quantidadeAtual')?.disable();

    this.exibirModalBootstrap();
  }

  salvarItem(): void {

    if (this.formEstoque.invalid) {
      this.formEstoque.markAllAsTouched();
      return;
    }

    // Inclui os campos desabilitados na edição
    const rawValues = this.formEstoque.getRawValue();

    // Envia somente os campos necessários para a API
    const itemParaEnviar = {
      id: rawValues.id || undefined,
      nome: String(rawValues.nome || '').trim(),
      quantidadeAtual: Number(rawValues.quantidadeAtual),
      quantidadeMinima: Number(rawValues.quantidadeMinima),
      unidadeMedida: rawValues.unidadeMedida,
      categoriaId: Number(rawValues.categoriaId)
    };

    Swal.fire({
      title: 'Salvando...',
      allowOutsideClick: false,
      allowEscapeKey: false,
      didOpen: () => Swal.showLoading()
    });

    this.estoqueService.salvar(itemParaEnviar).subscribe({

      next: () => {

        this.carregarEstoque();
        this.fecharModalBootstrap();

        Swal.fire({
          icon: 'success',
          title: 'Produto salvo com sucesso!',
          timer: 1500,
          showConfirmButton: false
        });
      },

      error: (err) => {

        let mensagem =
          'Não foi possível salvar o produto.';

        if (err.status === 401) {

          mensagem =
            'Sessão expirada. Realize o login novamente.';

        } else if (err.status === 403) {

          mensagem =
            'Você não possui permissão para esta operação.';

        } else if (err.error?.mensagem) {

          mensagem = err.error.mensagem;

        } else if (err.error?.errors) {

          mensagem = Object.values(err.error.errors)
            .flat()
            .join('\n');

        } else if (err.status === 404) {

          mensagem =
            'Produto não encontrado ou inativo.';

        } else if (err.status === 0) {

          mensagem =
            'Não foi possível conectar ao servidor.';
        }

        Swal.fire({
          icon: 'error',
          title: 'Erro ao salvar produto',
          text: mensagem,
          confirmButtonText: 'Entendi'
        });
      }
    });
  }

 excluir(id: number, nome: string): void {
  Swal.fire({
    title: 'Excluir produto?',
    text: `Deseja realmente excluir "${nome}"?`,
    icon: 'warning',
    showCancelButton: true,
    confirmButtonText: 'Sim, excluir',
    cancelButtonText: 'Cancelar'
  }).then(result => {
    if (!result.isConfirmed) return;

    this.estoqueService.excluir(id).subscribe({
      next: () => {
        this.carregarEstoque();

        Swal.fire({
          icon: 'success',
          title: 'Produto excluído com sucesso!',
          timer: 1500,
          showConfirmButton: false
        });
      },
      error: (err) => {
        if (err.status === 409) {
          Swal.fire({
            icon: 'info',
            title: 'Produto com histórico',
            text: err.error?.mensagem ||
              'Este produto possui movimentações registradas e não pode ser excluído.',
            confirmButtonText: 'Entendi'
          });
          return;
        }

        Swal.fire({
          icon: 'error',
          title: 'Erro ao excluir',
          text: err.error?.mensagem ||
            'Não foi possível excluir o produto.'
        });
      }
    });
  });
}

  // --- PAGINAÇÃO ---
  get totalPaginas(): number { return Math.ceil(this.itensFiltrados.length / this.itensPorPagina) || 1; }
  get itensPaginados(): ItemEstoque[] { return this.itensFiltrados.slice((this.paginaAtual - 1) * this.itensPorPagina, this.paginaAtual * this.itensPorPagina); }

  paginaAnterior(): void { if (this.paginaAtual > 1) this.paginaAtual--; }
  proximaPagina(): void { if (this.paginaAtual < this.totalPaginas) this.paginaAtual++; }
  irParaPagina(pagina: number | string): void { if (typeof pagina === 'number') this.paginaAtual = pagina; }

  get paginasVisiveis(): (number | string)[] {
    let paginas: (number | string)[] = [];
    for (let i = 1; i <= this.totalPaginas; i++) paginas.push(i);
    return paginas;
  }

  private exibirModalBootstrap() { document.getElementById('modalEstoque') && new bootstrap.Modal(document.getElementById('modalEstoque')).show(); }
  private fecharModalBootstrap() { const m = bootstrap.Modal.getInstance(document.getElementById('modalEstoque')); m?.hide(); }
}