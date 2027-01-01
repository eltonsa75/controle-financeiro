import { ComponentFixture, TestBed } from '@angular/core/testing';

import {
  criarProvedoresTeste
} from '../../testing/provedores-teste';

import { ListaLancamentosComponent } from './lista-lancamentos.component';

describe('ListaLancamentosComponent', () => {
  let component: ListaLancamentosComponent;
  let fixture: ComponentFixture<ListaLancamentosComponent>;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [ListaLancamentosComponent],
      providers: criarProvedoresTeste()
    })
    .compileComponents();

    fixture = TestBed.createComponent(ListaLancamentosComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
  });

  it('should create', () => {
    expect(component).toBeTruthy();
  });
});
