import {
  Router,
  NavigationEnd
} from '@angular/router';

import { Subject } from 'rxjs';

import { AppComponent } from './app.component';

describe('AppComponent', () => {

  let eventos: Subject<NavigationEnd>;

  function criarComponente(
    url: string = '/dashboard'
  ): AppComponent {

    eventos = new Subject<NavigationEnd>();

    const router = {
      url,
      events: eventos.asObservable()
    } as unknown as Router;

    return new AppComponent(router);
  }

  afterEach(() => {
    eventos.complete();
  });

  it('deve criar o componente', () => {

    const app = criarComponente();

    expect(app).toBeTruthy();
  });

  // Rotas públicas não devem mostrar o menu lateral.

  [
    '/login',
    '/cadastro',
    '/forgot-password',
    '/nova-senha'
  ].forEach(rota => {

    it(`deve ocultar o menu lateral em ${rota}`, () => {

      const app = criarComponente(rota);

      expect(app.mostrarSidebar).toBeFalse();
    });
  });

  it('deve exibir o menu lateral no dashboard', () => {

    const app = criarComponente('/dashboard');

    expect(app.mostrarSidebar).toBeTrue();
  });

  it('deve abrir e fechar o menu mobile', () => {

    const app = criarComponente();

    expect(app.menuMobileAberto).toBeFalse();

    app.abrirFecharMenuMobile();

    expect(app.menuMobileAberto).toBeTrue();

    app.abrirFecharMenuMobile();

    expect(app.menuMobileAberto).toBeFalse();
  });

  it('deve fechar o menu mobile explicitamente', () => {

    const app = criarComponente();

    app.abrirFecharMenuMobile();

    expect(app.menuMobileAberto).toBeTrue();

    app.fecharMenuMobile();

    expect(app.menuMobileAberto).toBeFalse();
  });

  it('deve atualizar o menu lateral após navegação', () => {

    const app = criarComponente('/login');

    expect(app.mostrarSidebar).toBeFalse();

    eventos.next(
      new NavigationEnd(
        1,
        '/dashboard',
        '/dashboard'
      )
    );

    expect(app.mostrarSidebar).toBeTrue();
  });

  it('deve fechar o menu mobile após navegação', () => {

    const app = criarComponente('/dashboard');

    app.abrirFecharMenuMobile();

    expect(app.menuMobileAberto).toBeTrue();

    eventos.next(
      new NavigationEnd(
        1,
        '/compras',
        '/compras'
      )
    );

    expect(app.menuMobileAberto).toBeFalse();
  });
});