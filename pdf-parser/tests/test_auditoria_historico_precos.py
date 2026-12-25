# ============================================================
# COMPRAS INTELIGENTES
# CI-024.04.06 - Testes da auditoria integrada do historico
# ============================================================

import io
import sys

from dataclasses import replace
from datetime import date, datetime
from decimal import Decimal, DecimalException

import pytest

import auditoria_historico_precos as auditoria

from auditoria_historico_precos import (
    interpretar_registro_historico,
    auditar_historico_precos,
    exibir_relatorio_historico,
    main,
)


DATA_REFERENCIA = date(2026, 12, 24)

CNPJ_ASSAI = "06057223042338"


# ============================================================
# Auxiliar para simular a saida do MySQL
# ============================================================

def criar_linha(
    item_id=1,
    lancamento_id=10,
    usuario="usuario-teste-a",
    estabelecimento="SUPERMERCADO TESTE",
    cnpj=CNPJ_ASSAI,
    data_emissao="2026-12-10 00:00:00",
    descricao="ARROZ KICALDO 5KG",
    descricao_normalizada="ARROZ KICALDO 5KG",
    codigo="000123",
    quantidade="1",
    unidade="un",
    preco="25.00",
    total="25.00"
):

    def codificar(valor):

        return valor.encode("utf-8").hex()

    identificador = (
        f"{cnpj}:{codigo}"
        if cnpj and codigo
        else ""
    )

    campos = [
        str(item_id),
        str(lancamento_id),
        codificar(usuario),
        codificar(estabelecimento),
        codificar(cnpj),
        data_emissao,
        codificar(descricao),
        codificar(descricao_normalizada),
        codificar(codigo),
        codificar(identificador),
        quantidade,
        codificar(unidade),
        preco,
        total,
    ]

    return "\t".join(campos) + "\n"


# ============================================================
# 1. Interpretacao dos registros recebidos
# ============================================================

@pytest.mark.parametrize(
    "total_recebido,total_esperado",
    [
        ("25.00", Decimal("25.00")),
        ("NULL", None),
    ]
)
def test_interpretacao_registro(
    total_recebido,
    total_esperado
):

    linha = criar_linha(
        descricao="CAFÉ 500G",
        descricao_normalizada="CAFE 500G",
        total=total_recebido
    )

    registro = interpretar_registro_historico(
        linha
    )

    assert registro.item_id == 1

    assert registro.lancamento_id == 10

    assert registro.usuario_id == "usuario-teste-a"

    assert registro.cnpj_emitente == CNPJ_ASSAI

    assert registro.descricao == "CAFÉ 500G"

    assert registro.codigo_produto == "000123"

    assert registro.identificador_produto == (
        f"{CNPJ_ASSAI}:000123"
    )

    assert registro.quantidade == Decimal("1")

    assert registro.preco_unitario == Decimal("25.00")

    assert registro.valor_total == total_esperado

    assert registro.origem_valor is None

    assert registro.metodo_extracao is None

    assert registro.quantidade_refere_embalagem is False


# ============================================================
# 2. Rejeicao de registros malformados
# ============================================================

def test_quantidade_campos_invalida():

    with pytest.raises(ValueError):

        interpretar_registro_historico(
            "1\t2\n"
        )


@pytest.mark.parametrize(
    "indice,valor,excecao",
    [
        (0, "ABC", ValueError),
        (2, "ZZ", ValueError),
        (10, "ABC", DecimalException),
    ]
)
def test_campos_invalidos(
    indice,
    valor,
    excecao
):

    campos = criar_linha().rstrip("\n").split("\t")

    campos[indice] = valor

    linha = "\t".join(campos)

    with pytest.raises(excecao):

        interpretar_registro_historico(linha)


# ============================================================
# 3. Auditoria integrada dos dados historicos
# ============================================================

def test_auditoria_integrada():

    registro = interpretar_registro_historico(
        criar_linha()
    )

    registros = [

        registro,

        # Duplicidade identica
        registro,

        # Preco calculado por falta do total
        interpretar_registro_historico(
            criar_linha(
                item_id=2,
                lancamento_id=11,
                data_emissao="2026-12-12 00:00:00",
                total="NULL"
            )
        ),

        # Nota sem identificacao de estabelecimento
        interpretar_registro_historico(
            criar_linha(
                item_id=3,
                lancamento_id=12,
                cnpj="",
                codigo=""
            )
        ),

        # Produto sem conteudo suficiente
        interpretar_registro_historico(
            criar_linha(
                item_id=4,
                lancamento_id=13,
                descricao="ESPONJA EXTREMA",
                descricao_normalizada="ESPONJA EXTREMA",
                codigo="000456"
            )
        ),
    ]

    resultado = auditar_historico_precos(
        registros,
        DATA_REFERENCIA
    )

    assert resultado["total_registros"] == 5

    assert resultado["total_compras_recebidas"] == 4

    assert resultado["total_identificados"] == 3

    assert resultado["total_grupos_comerciais"] == 2

    assert resultado["total_duplicados_identicos"] == 1

    assert resultado["total_observacoes_series"] == 2

    assert resultado[
        "total_observacoes_consolidadas"
    ] == 2

    assert resultado["total_compras_consolidadas"] == 2

    assert resultado["total_series"] == 2

    assert resultado["total_revisao"] == 2

    assert resultado["total_validado"] == 0

    assert resultado["total_estimado"] == 1

    assert resultado[
        "total_origem_nao_verificada"
    ] == 1

    assert resultado["total_qualidade_baixa"] == 2

    assert resultado[
        "total_aptas_referencia_historica"
    ] == 0

    assert resultado[
        "motivos_revisao"
    ]["cnpj_ausente"] == 1

    assert resultado["conciliacao_registros"] is True


# ============================================================
# 4. Conciliacao com registros conflitantes
# ============================================================

def test_auditoria_registros_conflitantes():

    registros = [

        interpretar_registro_historico(
            criar_linha()
        ),

        interpretar_registro_historico(
            criar_linha(
                preco="26.00",
                total="26.00"
            )
        ),
    ]

    resultado = auditar_historico_precos(
        registros,
        DATA_REFERENCIA
    )

    assert resultado["total_registros"] == 2

    assert resultado["total_registros_conflitantes"] == 2

    assert resultado["total_revisao"] == 2

    assert resultado["total_series"] == 0

    assert resultado[
        "motivos_revisao"
    ]["registro_duplicado_conflitante"] == 2

    assert resultado["conciliacao_registros"] is True


# ============================================================
# 5. Serie validada com qualidade alta
# ============================================================

def test_auditoria_historico_validado():

    # Cenario sintetico com origem fiscal conhecida.
    # A auditoria da base historica nao presume essa origem.

    registro = interpretar_registro_historico(
        criar_linha()
    )

    registros = [

        replace(
            registro,
            item_id=1,
            lancamento_id=101,
            data_emissao=datetime(2026, 12, 1),
            origem_valor="fiscal_extraido",
            metodo_extracao="total_explicito"
        ),

        replace(
            registro,
            item_id=2,
            lancamento_id=102,
            data_emissao=datetime(2026, 12, 10),
            origem_valor="fiscal_extraido",
            metodo_extracao="total_explicito"
        ),

        replace(
            registro,
            item_id=3,
            lancamento_id=103,
            data_emissao=datetime(2026, 12, 20),
            origem_valor="fiscal_extraido",
            metodo_extracao="total_explicito"
        ),
    ]

    resultado = auditar_historico_precos(
        registros,
        DATA_REFERENCIA
    )

    assert resultado["total_registros"] == 3

    assert resultado["total_validado"] == 3

    assert resultado["total_series"] == 1

    assert resultado["total_qualidade_alta"] == 1

    assert resultado[
        "total_aptas_analise_temporal"
    ] == 1

    assert resultado[
        "total_aptas_referencia_historica"
    ] == 1

    assert resultado["conciliacao_registros"] is True

    indicadores = next(
        iter(resultado["indicadores"].values())
    )

    assert indicadores[
        "preco_medio_ponderado"
    ] == Decimal("5")


# ============================================================
# 6. Validacao da exibicao do relatorio
# ============================================================

def test_exibir_relatorio(capsys):

    registro = interpretar_registro_historico(
        criar_linha()
    )

    resultado = auditar_historico_precos(
        [registro],
        DATA_REFERENCIA
    )

    exibir_relatorio_historico(resultado)

    saida = capsys.readouterr().out

    assert "Registros recebidos: 1" in saida

    assert "Series historicas: 1" in saida

    assert "Conciliacao dos registros: OK" in saida

    assert "Qualidade: baixa" in saida

    assert "Media ponderada: 5.00" in saida

    assert "usuario-teste-a" not in saida


# ============================================================
# 7. Validacao da entrada do auditor
# ============================================================

@pytest.mark.parametrize(
    "argumentos,mensagem",
    [
        ([], "Informe a data de referencia"),

        (["data-invalida"], "Data de referencia invalida"),
    ]
)
def test_argumentos_invalidos(
    argumentos,
    mensagem,
    capsys
):

    resultado = main(argumentos)

    saida = capsys.readouterr()

    assert resultado == 1

    assert mensagem in saida.err


def test_entrada_vazia(monkeypatch, capsys):

    monkeypatch.setattr(
        sys,
        "stdin",
        io.StringIO("")
    )

    resultado = main(["2026-12-24"])

    saida = capsys.readouterr()

    assert resultado == 1

    assert "Nenhum registro recebido" in saida.err


def test_entrada_invalida(monkeypatch, capsys):

    monkeypatch.setattr(
        sys,
        "stdin",
        io.StringIO("1\t2\n")
    )

    resultado = main(["2026-12-24"])

    saida = capsys.readouterr()

    assert resultado == 1

    assert "Erro na linha 1" in saida.err


def test_entrada_valida(monkeypatch, capsys):

    monkeypatch.setattr(
        sys,
        "stdin",
        io.StringIO(criar_linha())
    )

    resultado = main(["2026-12-24"])

    saida = capsys.readouterr()

    assert resultado == 0

    assert "Conciliacao dos registros: OK" in saida.out

    assert "AUDITORIA CONCLUIDA" in saida.out


# ============================================================
# 8. Protecao da conciliacao
# ============================================================

def test_falha_conciliacao(monkeypatch):

    monkeypatch.setattr(
        sys,
        "stdin",
        io.StringIO(criar_linha())
    )

    monkeypatch.setattr(
        auditoria,
        "auditar_historico_precos",
        lambda registros, data_referencia: {
            "conciliacao_registros": False
        }
    )

    monkeypatch.setattr(
        auditoria,
        "exibir_relatorio_historico",
        lambda resumo: None
    )

    resultado = main(["2026-12-24"])

    assert resultado == 1