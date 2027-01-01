import { Injectable, inject } from '@angular/core';

import {
  HttpClient,
  HttpParams
} from '@angular/common/http';

import { Observable } from 'rxjs';

import { environment } from '../../environments/environment';

import {
  FiltroInteligenciaPrecos,
  ConsultaItensInteligenciaPrecos,
  FiltroEquivalencias,
  ConsultaEquivalenciasProdutos,
  CriarEquivalenciaProduto,
  DecisaoEquivalenciaProduto,
  ResultadoEquivalencia,
  ConsultaComparacaoPrecos,
  ComparacaoPrecos
} from '../models/inteligencia-precos.model';

@Injectable({
  providedIn: 'root'
})
export class InteligenciaPrecosService {

  private readonly http = inject(HttpClient);

  private readonly apiUrl =
    environment.apiUrl.replace(/\/+$/, '');

  // 1. Consultar histórico de produtos

  listarItens(
    filtro: FiltroInteligenciaPrecos = {}
  ): Observable<ConsultaItensInteligenciaPrecos> {

    let params = new HttpParams();

    if (filtro.dataInicio !== undefined) {
      params = params.set(
        'dataInicio',
        filtro.dataInicio
      );
    }

    if (filtro.dataFimExclusiva !== undefined) {
      params = params.set(
        'dataFimExclusiva',
        filtro.dataFimExclusiva
      );
    }

    if (filtro.cnpjEmitente !== undefined) {
      params = params.set(
        'cnpjEmitente',
        filtro.cnpjEmitente
      );
    }

    if (filtro.identificadorProduto !== undefined) {
      params = params.set(
        'identificadorProduto',
        filtro.identificadorProduto
      );
    }

    if (filtro.pagina !== undefined) {
      params = params.set('pagina', filtro.pagina);
    }

    if (filtro.tamanhoPagina !== undefined) {
      params = params.set(
        'tamanhoPagina',
        filtro.tamanhoPagina
      );
    }

    return this.http.get<ConsultaItensInteligenciaPrecos>(
      `${this.apiUrl}/inteligencia-precos/itens`,
      { params }
    );
  }

  // 2. Consultar equivalências

  listarEquivalencias(
    filtro: FiltroEquivalencias = {}
  ): Observable<ConsultaEquivalenciasProdutos> {

    let params = new HttpParams();

    if (filtro.status !== undefined) {
      params = params.set('status', filtro.status);
    }

    if (filtro.pagina !== undefined) {
      params = params.set('pagina', filtro.pagina);
    }

    if (filtro.tamanhoPagina !== undefined) {
      params = params.set(
        'tamanhoPagina',
        filtro.tamanhoPagina
      );
    }

    return this.http.get<ConsultaEquivalenciasProdutos>(
      `${this.apiUrl}/equivalencias-produtos`,
      { params }
    );
  }

  // 3. Criar equivalência pendente

  criarEquivalencia(
    requisicao: CriarEquivalenciaProduto
  ): Observable<ResultadoEquivalencia> {

    return this.http.post<ResultadoEquivalencia>(
      `${this.apiUrl}/equivalencias-produtos`,
      requisicao
    );
  }

  // 4. Confirmar, rejeitar ou revogar

  registrarDecisao(
    id: string,
    requisicao: DecisaoEquivalenciaProduto
  ): Observable<ResultadoEquivalencia> {

    const identificador = encodeURIComponent(id);

    return this.http.post<ResultadoEquivalencia>(
      `${this.apiUrl}/equivalencias-produtos/${identificador}/decisao`,
      requisicao
    );
  }

  // 5. Comparar preços

  analisarComparacao(
    requisicao: ConsultaComparacaoPrecos
  ): Observable<ComparacaoPrecos> {

    return this.http.post<ComparacaoPrecos>(
      `${this.apiUrl}/comparacao-precos/analisar`,
      requisicao
    );
  }
}