# ============================================================
# COMPRAS INTELIGENTES
# CI-024.03.07 - Testes de regressao da auditoria de precos
# ============================================================

import io
import sys

import pytest

from auditoria_precos import (
    interpretar_linha,
    auditar_precos,
    main,
    LIMITE_AMOSTRAS,
)


# ============================================================
# Auxiliar para criar registros de teste
# ============================================================

def criar_item(
    item_id=1,
    descricao="ARROZ",
    quantidade="2",
    unidade="kg",
    preco="10",
    total=None
):

    return {
        "id": item_id,
        "lancamento_id": 1,
        "descricao": descricao,
        "quantidade": quantidade,
        "unidade": unidade,
        "preco_unitario": preco,
        "valor_total": total,
    }


# ============================================================
# 1. Interpretacao dos dados recebidos do MySQL
# ============================================================

@pytest.mark.parametrize(
    "total_recebido,total_esperado",
    [
        ("NULL", None),
        ("12.50", "12.50"),
    ]
)
def test_interpretar_linha(
    total_recebido,
    total_esperado
):

    descricao_hex = "CAFÉ 500G".encode("utf-8").hex()

    unidade_hex = "un".encode("utf-8").hex()

    linha = (
        f"10\t20\t{descricao_hex}\t"
        f"{unidade_hex}\t1\t12.50\t"
        f"{total_recebido}\n"
    )

    resultado = interpretar_linha(linha)

    assert resultado["id"] == 10
    assert resultado["lancamento_id"] == 20
    assert resultado["descricao"] == "CAFÉ 500G"
    assert resultado["unidade"] == "un"
    assert resultado["quantidade"] == "1"
    assert resultado["preco_unitario"] == "12.50"
    assert resultado["valor_total"] == total_esperado


@pytest.mark.parametrize(
    "linha",
    [
        "1\t2",
        "1\t2\tZZ\t756E\t1\t10\tNULL",
        "ABC\t2\t4152524F5A\t6B67\t1\t10\tNULL",
    ]
)
def test_rejeitar_registros_invalidos(linha):

    with pytest.raises(ValueError):

        interpretar_linha(linha)


# ============================================================
# 2. Regressao dos cenarios encontrados na auditoria real
# ============================================================

@pytest.mark.parametrize(
    "descricao,quantidade,unidade,preco,total,"
    "normalizados,confianca,motivo",
    [
        # Produto vendido por peso
        (
            "ARROZ",
            "2", "kg", "10", None,
            1, "media",
            "valor_calculado"
        ),

        # Bisnaguinha com valor total sem origem persistida
        (
            "BISNAG KIM 300G",
            "1", "pc", "4.75", "4.75",
            1, "indeterminada",
            "origem_nao_verificada"
        ),

        # Produto sem conteudo identificado
        (
            "ESPONJA EXTREMA",
            "1", "un", "7.98", None,
            0, "media",
            "conteudo_embalagem_nao_identificado"
        ),

        # Quantidade comercial fracionaria
        (
            "BANANA NANICA",
            "2.4", "un", "6.98", None,
            0, "indeterminada",
            "quantidade_comercial_fracionaria"
        ),

        # Embalagem multipla nao confirmada
        (
            "CAPS 3COR 10X11G CLA",
            "1", "un", "16.90", None,
            0, "media",
            "quantidade_embalagem_nao_confirmada"
        ),

        # Dosagem de suplemento
        (
            "BWELL MAG 500MG 100S",
            "1", "un", "49.99", None,
            0, "media",
            "conteudo_embalagem_revisao"
        ),
    ]
)
def test_regressao_dados_reais(
    descricao,
    quantidade,
    unidade,
    preco,
    total,
    normalizados,
    confianca,
    motivo
):

    item = criar_item(
        descricao=descricao,
        quantidade=quantidade,
        unidade=unidade,
        preco=preco,
        total=total
    )

    resultado = auditar_precos([item])

    assert resultado["total_itens"] == 1

    assert resultado[
        "precos_normalizados"
    ] == normalizados

    assert resultado["elegiveis"] == 0

    assert resultado["status"]["revisao"] == 1

    assert resultado["confianca"][confianca] == 1

    assert resultado["motivos"][motivo] == 1


# ============================================================
# 3. Consolidacao dos indicadores
# ============================================================

def test_consolidacao_indicadores():

    itens = [
        criar_item(
            item_id=1,
            total=None
        ),

        criar_item(
            item_id=2,
            descricao="BISNAG KIM 300G",
            quantidade="1",
            unidade="pc",
            preco="4.75",
            total="4.75"
        ),

        criar_item(
            item_id=3,
            descricao="BANANA NANICA",
            quantidade="2.4",
            unidade="un",
            preco="6.98",
            total=None
        ),
    ]

    resultado = auditar_precos(itens)

    assert resultado["total_itens"] == 3
    assert resultado["com_valor_total"] == 1
    assert resultado["sem_valor_total"] == 2
    assert resultado["precos_normalizados"] == 2
    assert resultado["elegiveis"] == 0

    assert resultado["status"]["revisao"] == 3

    assert resultado["confianca"]["media"] == 1
    assert resultado["confianca"]["indeterminada"] == 2

    assert resultado["origens"]["calculado"] == 1
    assert resultado["origens"]["nao_verificada"] == 2

    assert resultado["por_unidade"]["kg"][
        "normalizados"
    ] == 1

    assert resultado["por_unidade"]["pc"][
        "normalizados"
    ] == 1

    assert resultado["por_unidade"]["un"][
        "normalizados"
    ] == 0

    assert sum(
        resultado["status"].values()
    ) == resultado["total_itens"]


# ============================================================
# 4. Limite de amostras por motivo de bloqueio
# ============================================================

def test_limite_amostras():

    itens = [
        criar_item(item_id=numero)
        for numero in range(1, 11)
    ]

    resultado = auditar_precos(itens)

    assert resultado["total_itens"] == 10

    assert resultado[
        "motivos"
    ]["valor_calculado"] == 10

    assert len(
        resultado["amostras"]["valor_calculado"]
    ) == LIMITE_AMOSTRAS

    assert [
        item["id"]
        for item in resultado[
            "amostras"
        ]["valor_calculado"]
    ] == [1, 2, 3]


# ============================================================
# 5. Testes da execucao do auditor via STDIN
# ============================================================

def test_execucao_sem_registros(monkeypatch, capsys):

    monkeypatch.setattr(
        sys,
        "stdin",
        io.StringIO("")
    )

    resultado = main()

    saida = capsys.readouterr()

    assert resultado == 1

    assert (
        "Nenhum registro recebido"
        in saida.err
    )


def test_execucao_com_registro_invalido(
    monkeypatch,
    capsys
):

    monkeypatch.setattr(
        sys,
        "stdin",
        io.StringIO("1\t2\n")
    )

    resultado = main()

    saida = capsys.readouterr()

    assert resultado == 1

    assert "Erro na linha 1" in saida.err


def test_execucao_com_registro_valido(
    monkeypatch,
    capsys
):

    linha = (
        "1\t2\t4152524F5A\t6B67"
        "\t2\t10\tNULL\n"
    )

    monkeypatch.setattr(
        sys,
        "stdin",
        io.StringIO(linha)
    )

    resultado = main()

    saida = capsys.readouterr()

    assert resultado == 0

    assert "Total de itens: 1" in saida.out
    assert "Precos normalizados: 1" in saida.out
    assert "Precos elegiveis: 0" in saida.out

    assert (
        "AUDITORIA CONCLUIDA - SOMENTE LEITURA"
        in saida.out
    )