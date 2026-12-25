from dataclasses import replace
from datetime import date

import pytest

from auditoria_historico_precos import (
    interpretar_registro_historico,
)

from auditoria_comparacao_precos import (
    auditar_comparacao_precos,
    exibir_relatorio_comparacao,
)


DATA_REFERENCIA = date(2026, 12, 24)


def criar_registro(
    item_id=1,
    cnpj="75315333026922",
    descricao="ARROZ KICALDO 5KG",
    codigo="001",
    usuario="usuario_teste",
):

    def hexadecimal(valor):

        return valor.encode("utf-8").hex()

    campos = [
        str(item_id),
        str(item_id),
        hexadecimal(usuario),
        hexadecimal("SUPERMERCADO TESTE"),
        hexadecimal(cnpj),
        "2026-12-22 00:00:00",
        hexadecimal(descricao),
        hexadecimal(descricao),
        hexadecimal(codigo),
        hexadecimal(f"{cnpj}:{codigo}"),
        "2",
        hexadecimal("un"),
        "25.00",
        "50.00",
    ]

    return interpretar_registro_historico(
        "\t".join(campos)
    )


@pytest.fixture
def registros():

    a = criar_registro()

    b = criar_registro(
        item_id=2,
        cnpj="06057223042338"
    )

    return a, b


# ============================================================
# 1. AUDITORIA SEM REGISTROS
# ============================================================

def test_auditoria_vazia():

    resultado = auditar_comparacao_precos(
        [],
        DATA_REFERENCIA
    )

    assert resultado["contadores"]["registros_recebidos"] == 0
    assert resultado["comparacoes_aprovadas"] == 0
    assert resultado["rankings_disponiveis"] == 0
    assert resultado["conciliacao_registros"] is True


# ============================================================
# 2. CANDIDATOS SEM CONFIRMACAO
# ============================================================

def test_candidato_sem_confirmacao(registros):

    a, b = registros

    resultado = auditar_comparacao_precos(
        [a, b],
        DATA_REFERENCIA
    )

    contadores = resultado["contadores"]

    assert contadores["registros_recebidos"] == 2
    assert contadores["registros_identificados"] == 2
    assert contadores["pares_analisados"] == 1
    assert contadores["candidato_equivalente"] == 1
    assert contadores["candidatos_bloqueados"] == 1

    assert resultado["comparacoes_aprovadas"] == 0
    assert resultado["rankings_disponiveis"] == 0
    assert resultado["economias_disponiveis"] == 0


# ============================================================
# 3. PRECOS SEM ORIGEM FISCAL
# ============================================================

def test_precos_sem_origem(registros):

    resultado = auditar_comparacao_precos(
        registros,
        DATA_REFERENCIA
    )

    assert resultado["contadores"].get(
        "precos_elegiveis", 0
    ) == 0

    assert resultado["contadores"][
        "precos_nao_elegiveis"
    ] == 2


# ============================================================
# 4. PRECOS VALIDOS SEM EQUIVALENCIA CONFIRMADA
# ============================================================

def test_precos_validos_nao_autorizam_comparacao(
    registros
):

    a, b = registros

    a = replace(
        a,
        origem_valor="fiscal_extraido",
        metodo_extracao="total_explicito"
    )

    b = replace(
        b,
        origem_valor="fiscal_extraido",
        metodo_extracao="total_explicito"
    )

    resultado = auditar_comparacao_precos(
        [a, b],
        DATA_REFERENCIA
    )

    assert resultado["contadores"][
        "precos_elegiveis"
    ] == 2

    assert resultado["contadores"][
        "pares_com_precos_elegiveis"
    ] == 1

    assert resultado["comparacoes_aprovadas"] == 0


# ============================================================
# 5. ISOLAMENTO ENTRE USUARIOS
# ============================================================

def test_bloquear_usuarios_diferentes(registros):

    a, b = registros

    b = replace(
        b,
        usuario_id="outro_usuario"
    )

    with pytest.raises(ValueError):

        auditar_comparacao_precos(
            [a, b],
            DATA_REFERENCIA
        )


# ============================================================
# 6. DUPLICIDADE
# ============================================================

def test_bloquear_itens_duplicados(registros):

    a, _ = registros

    with pytest.raises(ValueError):

        auditar_comparacao_precos(
            [a, a],
            DATA_REFERENCIA
        )


# ============================================================
# 7. MESMO ESTABELECIMENTO
# ============================================================

def test_nao_comparar_mesmo_estabelecimento(registros):

    a, _ = registros

    b = replace(
        a,
        item_id=3,
        lancamento_id=3
    )

    resultado = auditar_comparacao_precos(
        [a, b],
        DATA_REFERENCIA
    )

    assert resultado["contadores"].get(
        "pares_analisados", 0
    ) == 0


# ============================================================
# 8. PRODUTOS DIFERENTES
# ============================================================

def test_produtos_com_conteudos_diferentes(registros):

    a, b = registros

    b = replace(
        b,
        descricao="ARROZ KICALDO 1KG",
        descricao_normalizada="ARROZ KICALDO 1KG"
    )

    resultado = auditar_comparacao_precos(
        [a, b],
        DATA_REFERENCIA
    )

    assert resultado["contadores"]["diferente"] == 1


# ============================================================
# 9. REGISTRO SEM IDENTIFICACAO
# ============================================================

def test_registro_nao_identificado(registros):

    a, b = registros

    b = replace(
        b,
        cnpj_emitente=None,
        codigo_produto=None,
        identificador_produto=None
    )

    resultado = auditar_comparacao_precos(
        [a, b],
        DATA_REFERENCIA
    )

    assert resultado["contadores"][
        "registros_identificados"
    ] == 1

    assert resultado["contadores"][
        "registros_nao_identificados"
    ] == 1

    assert resultado["contadores"].get(
        "pares_analisados", 0
    ) == 0


# ============================================================
# 10. CONCILIACAO E RELATORIO
# ============================================================

def test_conciliacao_auditoria(registros):

    resultado = auditar_comparacao_precos(
        registros,
        DATA_REFERENCIA
    )

    assert resultado["conciliacao_registros"] is True
    assert resultado["conciliacao_precos"] is True
    assert resultado["conciliacao_pares"] is True


def test_exibir_relatorio(registros, capsys):

    resultado = auditar_comparacao_precos(
        registros,
        DATA_REFERENCIA
    )

    exibir_relatorio_comparacao(resultado)

    saida = capsys.readouterr().out

    assert "Registros: OK" in saida
    assert "Precos: OK" in saida
    assert "Pares: OK" in saida

    assert (
        "AUDITORIA CONCLUIDA - SOMENTE LEITURA"
        in saida
    )


def test_data_referencia_invalida(registros):

    with pytest.raises(ValueError):

        auditar_comparacao_precos(
            registros,
            "2026-12-24"
        )

