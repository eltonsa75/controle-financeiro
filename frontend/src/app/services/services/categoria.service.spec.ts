import { TestBed } from '@angular/core/testing';

import { CategoriaService } from './categoria.service';

import {
  criarProvedoresTeste
} from '../../testing/provedores-teste';

describe('CategoriaService', () => {

  let service: CategoriaService;

  beforeEach(() => {

    TestBed.configureTestingModule({
      providers: criarProvedoresTeste()
    });

    service = TestBed.inject(CategoriaService);
  });

  it('should be created', () => {
    expect(service).toBeTruthy();
  });
});