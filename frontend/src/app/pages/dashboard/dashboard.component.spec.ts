
import {
  ComponentFixture,
  TestBed,
  fakeAsync,
  tick
} from '@angular/core/testing';

import {
  criarProvedoresTeste
} from '../../testing/provedores-teste';

import {
  DashboardComponent
} from './dashboard.component';

describe('DashboardComponent', () => {

  let component: DashboardComponent;
  let fixture: ComponentFixture<DashboardComponent>;

  beforeEach(async () => {

    await TestBed.configureTestingModule({
      imports: [DashboardComponent],

      providers: criarProvedoresTeste()

    }).compileComponents();

    fixture = TestBed.createComponent(
      DashboardComponent
    );

    component = fixture.componentInstance;
  });

  it('deve criar o componente', () => {

    fixture.detectChanges();

    expect(component).toBeTruthy();
  });

  it('deve carregar a evolução após 300 milissegundos', fakeAsync(() => {

    spyOn(component, 'carregarDadosMensais');

    const carregarEvolucao = spyOn(
      component,
      'carregarEvolucaoMensal'
    );

    fixture.detectChanges();

    tick(299);

    expect(carregarEvolucao)
      .not.toHaveBeenCalled();

    tick(1);

    expect(carregarEvolucao)
      .toHaveBeenCalledTimes(1);
  }));

  it('deve cancelar o temporizador ao destruir o componente', fakeAsync(() => {

    spyOn(component, 'carregarDadosMensais');

    const carregarEvolucao = spyOn(
      component,
      'carregarEvolucaoMensal'
    );

    fixture.detectChanges();

    fixture.destroy();

    tick(300);

    expect(carregarEvolucao)
      .not.toHaveBeenCalled();
  }));

});
