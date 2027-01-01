import { Component } from '@angular/core';

import {
  provideHttpClient
} from '@angular/common/http';

import {
  provideHttpClientTesting
} from '@angular/common/http/testing';

import {
  provideRouter
} from '@angular/router';

import { Auth } from '@angular/fire/auth';

import { of } from 'rxjs';

import { AuthService } from '../services/auth.service';

// Componente auxiliar para navegação durante os testes.

@Component({
  standalone: true,
  template: ''
})
class RotaTesteComponent {}

// Infraestrutura exclusiva dos testes automatizados.

export function criarProvedoresTeste() {

  return [

    // HTTP sem comunicação com o servidor real.

    provideHttpClient(),

    ...provideHttpClientTesting(),

    // Navegação sem carregar as páginas reais.

    provideRouter([
      {
        path: '**',
        component: RotaTesteComponent
      }
    ]),

    // Firebase Auth simulado.

    {
      provide: Auth,

      useValue: {

        currentUser: null,

        authStateReady: () => Promise.resolve(),

        onAuthStateChanged: (
          callback: (usuario: null) => void
        ) => {
          callback(null);
          return () => {};
        },

        onIdTokenChanged: (
          callback: (usuario: null) => void
        ) => {
          callback(null);
          return () => {};
        }
      }
    },

    // Serviço de autenticação simulado.

    {
      provide: AuthService,

      useValue: {

        user$: of(null),

        getToken: () => Promise.resolve(null),

        isAuthenticated: () => false,

        logout: () => Promise.resolve(),

        login: () => Promise.reject(
          new Error('Login não configurado para este teste')
        ),

        registrar: () => Promise.reject(
          new Error('Cadastro não configurado para este teste')
        )
      }
    }
  ];
}