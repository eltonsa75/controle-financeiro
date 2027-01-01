import { ComponentFixture, TestBed } from '@angular/core/testing';

import {
  criarProvedoresTeste
} from '../../testing/provedores-teste';

import { CadastroComponent } from './cadastro.component';

describe('CadastroComponent', () => {
  let component: CadastroComponent;
  let fixture: ComponentFixture<CadastroComponent>;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
  imports: [CadastroComponent],
  providers: criarProvedoresTeste()
})
.compileComponents();

    fixture = TestBed.createComponent(CadastroComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
  });

  it('should create', () => {
    expect(component).toBeTruthy();
  });
});
