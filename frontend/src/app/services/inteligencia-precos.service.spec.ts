import {
  TestBed,
  fakeAsync,
  flushMicrotasks
} from '@angular/core/testing';

import {
  provideHttpClient,
  HttpErrorResponse,
  withInterceptors
} from '@angular/common/http';

import {
  provideHttpClientTesting,
  HttpTestingController
} from '@angular/common/http/testing';

import { AuthService } from './auth.service';

import {
  authInterceptor
} from './interceptors/auth.interceptor';

import { environment } from '../../environments/environment';

import {
  InteligenciaPrecosService
} from './inteligencia-precos.service';

describe('InteligenciaPrecosService', () => {

  let service: InteligenciaPrecosService;
  let httpMock: HttpTestingController;

  const apiUrl =
    environment.apiUrl.replace(/\/+$/, '');

  beforeEach(() => {

    TestBed.configureTestingModule({
      providers: [
        InteligenciaPrecosService,
        provideHttpClient(),
        provideHttpClientTesting()
      ]
    });

    service = TestBed.inject(
      InteligenciaPrecosService
    );

    httpMock = TestBed.inject(
      HttpTestingController
    );
  });

  afterEach(() => {
    httpMock.verify();
  });

  // ====================================================
  // 1. Consulta de produtos
  // ====================================================

  it('deve consultar itens sem filtros', () => {

    service.listarItens().subscribe(resposta => {
      expect(resposta.totalRegistros).toBe(0);
      expect(resposta.itens).toEqual([]);
    });

    const req = httpMock.expectOne(
      `${apiUrl}/inteligencia-precos/itens`
    );

    expect(req.request.method).toBe('GET');
    expect(req.request.params.keys()).toEqual([]);

    req.flush({
      status: 'ok',
      dataInicio: '2026-12-01',
      dataFimExclusiva: '2027-01-01',
      pagina: 1,
      tamanhoPagina: 50,
      totalRegistros: 0,
      totalPaginas: 0,
      itens: []
    });
  });

  it('deve encaminhar os filtros de produtos', () => {

    service.listarItens({
      dataInicio: '2026-12-20',
      dataFimExclusiva: '2026-12-22',
      cnpjEmitente: '11222333000181',
      identificadorProduto: '11222333000181:00123',
      pagina: 2,
      tamanhoPagina: 10
    }).subscribe();

    const req = httpMock.expectOne(
      request =>
        request.url === `${apiUrl}/inteligencia-precos/itens`
    );

    expect(req.request.method).toBe('GET');

    expect(
      req.request.params.get('dataInicio')
    ).toBe('2026-12-20');

    expect(
      req.request.params.get('dataFimExclusiva')
    ).toBe('2026-12-22');

    expect(
      req.request.params.get('cnpjEmitente')
    ).toBe('11222333000181');

    expect(
      req.request.params.get('identificadorProduto')
    ).toBe('11222333000181:00123');

    expect(
      req.request.params.get('pagina')
    ).toBe('2');

    expect(
      req.request.params.get('tamanhoPagina')
    ).toBe('10');

    expect(
      req.request.params.has('usuarioId')
    ).toBeFalse();

    req.flush({
      status: 'ok',
      itens: []
    });
  });

  // ====================================================
  // 2. Consulta de equivalências
  // ====================================================

  it('deve consultar equivalências', () => {

    service.listarEquivalencias({
      status: 'pendente',
      pagina: 1,
      tamanhoPagina: 20
    }).subscribe();

    const req = httpMock.expectOne(
      request =>
        request.url === `${apiUrl}/equivalencias-produtos`
    );

    expect(req.request.method).toBe('GET');

    expect(
      req.request.params.get('status')
    ).toBe('pendente');

    expect(
      req.request.params.get('pagina')
    ).toBe('1');

    expect(
      req.request.params.get('tamanhoPagina')
    ).toBe('20');

    expect(
      req.request.params.has('usuarioId')
    ).toBeFalse();

    req.flush({
      status: 'ok',
      equivalencias: []
    });
  });

  // ====================================================
  // 3. Criar equivalência
  // ====================================================

  it('deve criar uma equivalência pendente', () => {

    service.criarEquivalencia({
      itemIdA: 1,
      itemIdB: 2
    }).subscribe(resposta => {

      expect(resposta.sucesso).toBeTrue();

      expect(
        resposta.statusEquivalencia
      ).toBe('pendente');

      expect(resposta.versao).toBe('1');
    });

    const req = httpMock.expectOne(
      `${apiUrl}/equivalencias-produtos`
    );

    expect(req.request.method).toBe('POST');

    expect(req.request.body).toEqual({
      itemIdA: 1,
      itemIdB: 2
    });

    req.flush({
      sucesso: true,
      status: 'criado',
      motivo: null,
      equivalenciaId: '1',
      statusEquivalencia: 'pendente',
      versao: '1'
    }, {
      status: 201,
      statusText: 'Created'
    });
  });

  // ====================================================
  // 4. Registrar decisão e preservar versão
  // ====================================================

  it('deve preservar a precisão do ID e da versão', () => {

    const id = '9007199254740993';
    const versao = '9007199254740995';

    service.registrarDecisao(id, {
      versaoEsperada: versao,
      acao: 'confirmar'
    }).subscribe();

    const req = httpMock.expectOne(
      `${apiUrl}/equivalencias-produtos/${id}/decisao`
    );

    expect(req.request.method).toBe('POST');

    expect(req.request.body).toEqual({
      versaoEsperada: versao,
      acao: 'confirmar'
    });

    expect(
      typeof req.request.body.versaoEsperada
    ).toBe('string');

    req.flush({
      sucesso: true,
      status: 'atualizado',
      motivo: null,
      equivalenciaId: id,
      statusEquivalencia: 'confirmada',
      versao: '9007199254740996'
    });
  });

  it('deve encaminhar a justificativa da rejeição', () => {

    service.registrarDecisao('1', {
      versaoEsperada: '1',
      acao: 'rejeitar',
      motivoDecisao: 'Produtos diferentes'
    }).subscribe();

    const req = httpMock.expectOne(
      `${apiUrl}/equivalencias-produtos/1/decisao`
    );

    expect(req.request.body).toEqual({
      versaoEsperada: '1',
      acao: 'rejeitar',
      motivoDecisao: 'Produtos diferentes'
    });

    req.flush({
      sucesso: true,
      status: 'atualizado',
      motivo: null,
      equivalenciaId: '1',
      statusEquivalencia: 'rejeitada',
      versao: '2'
    });
  });

  // ====================================================
  // 5. Comparação de preços
  // ====================================================

  it('deve solicitar comparação somente pelos IDs', () => {

    service.analisarComparacao({
      itemIdReferencia: 1,
      itensIds: [1, 2]
    }).subscribe(resposta => {
      expect(resposta.rankingDisponivel).toBeTrue();
      expect(resposta.economiaDisponivel).toBeTrue();
      expect(resposta.precoAtualConfirmado).toBeFalse();
    });

    const req = httpMock.expectOne(
      `${apiUrl}/comparacao-precos/analisar`
    );

    expect(req.request.method).toBe('POST');

    expect(req.request.body).toEqual({
      itemIdReferencia: 1,
      itensIds: [1, 2]
    });

    req.flush({
      status: 'classificado',
      itemIdReferencia: 1,
      rankingDisponivel: true,
      economiaDisponivel: true,
      precoAtualConfirmado: false
    });
  });

  // ====================================================
  // 6. Tratamento de erros
  // ====================================================

  it('deve propagar conflito de versão HTTP 409', () => {

    let erroRecebido: HttpErrorResponse | undefined;

    service.registrarDecisao('1', {
      versaoEsperada: '1',
      acao: 'confirmar'
    }).subscribe({
      next: () => fail('Deveria retornar conflito'),
      error: erro => {
        erroRecebido = erro;
      }
    });

    const req = httpMock.expectOne(
      `${apiUrl}/equivalencias-produtos/1/decisao`
    );

    req.flush({
      sucesso: false,
      status: 'conflito',
      motivo: 'versao_desatualizada',
      equivalenciaId: '1',
      statusEquivalencia: 'confirmada',
      versao: '2'
    }, {
      status: 409,
      statusText: 'Conflict'
    });

    expect(erroRecebido?.status).toBe(409);

    expect(
      erroRecebido?.error.motivo
    ).toBe('versao_desatualizada');

    expect(
      erroRecebido?.error.versao
    ).toBe('2');
  });

  it('deve propagar indisponibilidade HTTP 503', () => {

    let erroRecebido: HttpErrorResponse | undefined;

    service.analisarComparacao({
      itemIdReferencia: 1,
      itensIds: [1, 2]
    }).subscribe({
      next: () => fail('Deveria retornar indisponibilidade'),
      error: erro => {
        erroRecebido = erro;
      }
    });

    const req = httpMock.expectOne(
      `${apiUrl}/comparacao-precos/analisar`
    );

    req.flush({
      status: 'revisao',
      motivo: 'motor_indisponivel'
    }, {
      status: 503,
      statusText: 'Service Unavailable'
    });

    expect(erroRecebido?.status).toBe(503);
  });
});

describe('InteligenciaPrecosService com JWT', () => {

  let service: InteligenciaPrecosService;
  let httpMock: HttpTestingController;

  let token: string | null;

  const apiUrl =
    environment.apiUrl.replace(/\/+$/, '');

  beforeEach(() => {

    token = 'token-ficticio-ci024';

    TestBed.configureTestingModule({
      providers: [

        InteligenciaPrecosService,

        {
          provide: AuthService,

          useValue: {
            getToken: () => Promise.resolve(token)
          }
        },

        provideHttpClient(
          withInterceptors([authInterceptor])
        ),

        provideHttpClientTesting()
      ]
    });

    service = TestBed.inject(
      InteligenciaPrecosService
    );

    httpMock = TestBed.inject(
      HttpTestingController
    );
  });

  afterEach(() => {
    httpMock.verify();
  });

  it('deve enviar JWT nas cinco operações da API', fakeAsync(() => {

    service.listarItens().subscribe();

    service.listarEquivalencias().subscribe();

    service.criarEquivalencia({
      itemIdA: 1,
      itemIdB: 2
    }).subscribe();

    service.registrarDecisao('1', {
      versaoEsperada: '1',
      acao: 'confirmar'
    }).subscribe();

    service.analisarComparacao({
      itemIdReferencia: 1,
      itensIds: [1, 2]
    }).subscribe();

    flushMicrotasks();

    const requisicoes = httpMock.match(
      req => req.url.startsWith(`${apiUrl}/`)
    );

    expect(requisicoes.length).toBe(5);

    requisicoes.forEach(req => {

      expect(
        req.request.headers.get('Authorization')
      ).toBe('Bearer token-ficticio-ci024');

      req.flush({});
    });
  }));

  it('não deve fabricar token quando o usuário não está autenticado',
    fakeAsync(() => {

      token = null;

      let statusRecebido: number | undefined;

      service.listarItens().subscribe({

        next: () => fail('Esperado HTTP 401'),

        error: erro => {
          statusRecebido = erro.status;
        }
      });

      flushMicrotasks();

      const req = httpMock.expectOne(
        `${apiUrl}/inteligencia-precos/itens`
      );

      expect(
        req.request.headers.has('Authorization')
      ).toBeFalse();

      req.flush({}, {
        status: 401,
        statusText: 'Unauthorized'
      });

      expect(statusRecebido).toBe(401);
    }));
});