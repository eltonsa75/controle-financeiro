import { criarProvedoresTeste } from '../../testing/provedores-teste';
import { ComponentFixture, TestBed } from '@angular/core/testing';

import { LancamentosComponent } from './lancamentos.component';

describe('LancamentosComponent', () => {
  let component: LancamentosComponent;
  let fixture: ComponentFixture<LancamentosComponent>;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [LancamentosComponent],
      providers: criarProvedoresTeste()
    })
    .compileComponents();

    fixture = TestBed.createComponent(LancamentosComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
  });

  it('should create', () => {
    expect(component).toBeTruthy();
  });
});
