# ============================================================
# COMPRAS INTELIGENTES
# CI-024.04.06 - Auditoria integrada do historico de precos
# ============================================================

import sys

from collections import Counter
from datetime import date, datetime
from decimal import Decimal, DecimalException

from historico_precos import (
    RegistroHistoricoPreco,
    agrupar_historico_por_estabelecimento,
)

from qualidade_historico import (
    avaliar_qualidade_historicos,
)


VERSAO_AUDITORIA_HISTORICO = "1.0.0"

LIMITE_AMOSTRAS = 10


# ============================================================
# 1. Decodificacao dos campos textuais
# ============================================================

def decodificar_hex(valor):

    return bytes.fromhex(valor).decode("utf-8")


# ============================================================
# 2. Interpretacao dos registros recebidos do MySQL
# ============================================================

def interpretar_registro_historico(linha):

    campos = linha.rstrip("\r\n").split("\t")

    if len(campos) != 14:

        raise ValueError(
            "Registro invalido: esperados 14 campos."
        )

    (
        item_id,
        lancamento_id,
        usuario_hex,
        estabelecimento_hex,
        cnpj_hex,
        data_emissao,
        descricao_hex,
        descricao_normalizada_hex,
        codigo_hex,
        identificador_hex,
        quantidade,
        unidade_hex,
        preco,
        valor_total,
    ) = campos

    return RegistroHistoricoPreco(
        item_id=int(item_id),

        lancamento_id=int(lancamento_id),

        usuario_id=decodificar_hex(
            usuario_hex
        ),

        estabelecimento=decodificar_hex(
            estabelecimento_hex
        ),

        cnpj_emitente=(
            decodificar_hex(cnpj_hex)
            or None
        ),

        data_emissao=datetime.fromisoformat(
            data_emissao
        ),

        descricao=decodificar_hex(
            descricao_hex
        ),

        descricao_normalizada=(
            decodificar_hex(descricao_normalizada_hex)
            or None
        ),

        codigo_produto=(
            decodificar_hex(codigo_hex)
            or None
        ),

        identificador_produto=(
            decodificar_hex(identificador_hex)
            or None
        ),

        quantidade=Decimal(quantidade),

        unidade=decodificar_hex(
            unidade_hex
        ),

        preco_unitario=Decimal(preco),

        valor_total=(
            None
            if valor_total == "NULL"
            else Decimal(valor_total)
        ),

        # A base historica ainda nao possui
        # rastreabilidade financeira persistida.

        origem_valor=None,

        metodo_extracao=None,

        quantidade_refere_embalagem=False,
    )


# ============================================================
# 3. Executa a auditoria integrada
# ============================================================

def auditar_historico_precos(
    registros,
    data_referencia
):

    registros = list(registros)

    qualidade = avaliar_qualidade_historicos(
        registros,
        data_referencia
    )

    estatisticas = qualidade["historico"]

    consolidacao = estatisticas["consolidacao"]

    historico = consolidacao["historico"]

    preparacao = historico["preparacao"]

    agrupamento = agrupar_historico_por_estabelecimento(
        preparacao["registros_preparados"]
    )

    compras_recebidas = {
        (
            registro.usuario_id,
            registro.lancamento_id
        )
        for registro in registros
    }

    motivos_revisao = Counter()

    for revisao in consolidacao["em_revisao"]:

        motivos_revisao.update(
            revisao["motivos"]
        )

    resumo = {
        "data_referencia": data_referencia,

        "total_registros": len(registros),

        "total_compras_recebidas": len(
            compras_recebidas
        ),

        "total_identificados": (
            agrupamento["total_identificados"]
        ),

        "total_grupos_comerciais": (
            agrupamento["total_grupos"]
        ),

        "total_duplicados_identicos": (
            preparacao["total_duplicados_identicos"]
        ),

        "total_registros_conflitantes": (
            preparacao["total_registros_conflitantes"]
        ),

        "total_observacoes_series": (
            historico["total_observacoes"]
        ),

        "total_observacoes_consolidadas": (
            consolidacao["total_observacoes_consolidadas"]
        ),

        "total_compras_consolidadas": (
            consolidacao["total_compras_distintas"]
        ),

        "total_series": consolidacao["total_series"],

        "total_series_com_indicadores": (
            estatisticas["total_series_com_indicadores"]
        ),

        "total_series_sem_indicadores": (
            estatisticas["total_series_sem_indicadores"]
        ),

        "total_validado": historico["total_validado"],

        "total_estimado": historico["total_estimado"],

        "total_origem_nao_verificada": (
            historico["total_origem_nao_verificada"]
        ),

        "total_revisao": consolidacao["total_revisao"],

        "total_qualidade_alta": (
            qualidade["total_qualidade_alta"]
        ),

        "total_qualidade_media": (
            qualidade["total_qualidade_media"]
        ),

        "total_qualidade_baixa": (
            qualidade["total_qualidade_baixa"]
        ),

        "total_qualidade_invalida": (
            qualidade["total_invalidas"]
        ),

        "total_aptas_analise_temporal": (
            qualidade["total_aptas_analise_temporal"]
        ),

        "total_aptas_referencia_historica": (
            qualidade["total_aptas_referencia_historica"]
        ),

        "motivos_revisao": motivos_revisao,

        "indicadores": estatisticas["indicadores"],

        "qualidade_series": qualidade["qualidade_series"],

        "observacoes": historico["series"],
    }

    # ========================================================
    # Confere a conciliacao da quantidade de registros
    # ========================================================

    total_conciliado = (
        resumo["total_observacoes_consolidadas"]
        + resumo["total_revisao"]
        + resumo["total_duplicados_identicos"]
    )

    resumo["conciliacao_registros"] = (
        total_conciliado == resumo["total_registros"]
    )

    return resumo


# ============================================================
# 4. Exibicao do relatorio
# ============================================================

def exibir_relatorio_historico(resumo):

    print("=" * 80)

    print("CI-024 - AUDITORIA INTEGRADA DO HISTORICO")

    print(
        f"Versao: {VERSAO_AUDITORIA_HISTORICO}"
    )

    print(
        f"Data de referencia: "
        f"{resumo['data_referencia']}"
    )

    print("=" * 80)

    print("\nCOBERTURA HISTORICA")
    print("-" * 80)

    campos = [
        ("Registros recebidos", "total_registros"),

        ("Compras recebidas", "total_compras_recebidas"),

        ("Registros identificados", "total_identificados"),

        ("Grupos comerciais", "total_grupos_comerciais"),

        ("Duplicados removidos", "total_duplicados_identicos"),

        (
            "Registros conflitantes",
            "total_registros_conflitantes"
        ),

        (
            "Observacoes nas series",
            "total_observacoes_series"
        ),

        (
            "Observacoes consolidadas",
            "total_observacoes_consolidadas"
        ),

        (
            "Compras consolidadas",
            "total_compras_consolidadas"
        ),

        ("Series historicas", "total_series"),

        (
            "Series com indicadores",
            "total_series_com_indicadores"
        ),

        (
            "Series sem indicadores",
            "total_series_sem_indicadores"
        ),

        ("Registros em revisao", "total_revisao"),
    ]

    for descricao, campo in campos:

        print(
            f"{descricao}: {resumo[campo]}"
        )

    print(
        "Conciliacao dos registros:",
        "OK" if resumo["conciliacao_registros"]
        else "DIVERGENCIA"
    )

    print("\nOBSERVACOES POR TIPO DE SERIE")
    print("-" * 80)

    print(
        f"Validadas: "
        f"{resumo['total_validado']}"
    )

    print(
        f"Estimadas: "
        f"{resumo['total_estimado']}"
    )

    print(
        f"Origem nao verificada: "
        f"{resumo['total_origem_nao_verificada']}"
    )

    print("\nQUALIDADE DAS SERIES")
    print("-" * 80)

    print(
        f"Alta: "
        f"{resumo['total_qualidade_alta']}"
    )

    print(
        f"Media: "
        f"{resumo['total_qualidade_media']}"
    )

    print(
        f"Baixa: "
        f"{resumo['total_qualidade_baixa']}"
    )

    print(
        f"Invalidas: "
        f"{resumo['total_qualidade_invalida']}"
    )

    print(
        f"Aptas para analise temporal validada: "
        f"{resumo['total_aptas_analise_temporal']}"
    )

    print(
        f"Aptas como referencia historica: "
        f"{resumo['total_aptas_referencia_historica']}"
    )

    print("\nMOTIVOS DE REVISAO")
    print("-" * 80)

    for motivo, total in resumo[
        "motivos_revisao"
    ].most_common():

        print(f"{motivo}: {total}")

    print("\nAMOSTRAS DOS INDICADORES HISTORICOS")
    print("-" * 80)

    amostras = list(
        resumo["indicadores"].items()
    )[:LIMITE_AMOSTRAS]

    for chave, indicadores in amostras:

        qualidade = resumo[
            "qualidade_series"
        ][chave]

        observacao = resumo["observacoes"][chave][0]

        registro = observacao["registro"]

        print()

        print(
            f"Produto: {registro.descricao}"
        )

        print(
            f"Estabelecimento: "
            f"{registro.estabelecimento}"
        )

        print(
            f"Tipo de serie: "
            f"{indicadores['tipo_serie']}"
        )

        print(
            f"Unidade base: "
            f"{indicadores['unidade_base']}"
        )

        print(
            f"Compras distintas: "
            f"{indicadores['total_compras']}"
        )

        print(
            f"Datas distintas: "
            f"{indicadores['total_datas_distintas']}"
        )

        print(
            f"Menor preco: "
            f"{indicadores['menor_preco']:.2f}"
        )

        print(
            f"Maior preco: "
            f"{indicadores['maior_preco']:.2f}"
        )

        print(
            f"Media ponderada: "
            f"{indicadores['preco_medio_ponderado']:.2f}"
        )

        print(
            f"Mediana: "
            f"{indicadores['preco_mediano']:.2f}"
        )

        ultimo = indicadores["ultimo_preco"]

        print(
            f"Ultimo preco: {ultimo:.2f}"
            if ultimo is not None
            else "Ultimo preco: indeterminado"
        )

        variacao = indicadores[
            "variacao_percentual"
        ]

        print(
            f"Variacao: {variacao:.2f}%"
            if variacao is not None
            else "Variacao: indisponivel"
        )

        print(
            f"Qualidade: "
            f"{qualidade['nivel_qualidade']}"
        )

        print(
            f"Limitacoes: "
            f"{qualidade['motivos']}"
        )

        print("-" * 80)

    print("\nAUDITORIA CONCLUIDA - SOMENTE LEITURA")
    print("=" * 80)


# ============================================================
# 5. Entrada via STDIN
# ============================================================

def main(argv=None):

    argumentos = (
        sys.argv[1:]
        if argv is None
        else argv
    )

    if len(argumentos) != 1:

        print(
            "Informe a data de referencia: AAAA-MM-DD",
            file=sys.stderr
        )

        return 1

    try:

        data_referencia = date.fromisoformat(
            argumentos[0]
        )

    except ValueError:

        print(
            "Data de referencia invalida.",
            file=sys.stderr
        )

        return 1

    registros = []

    for numero, linha in enumerate(
        sys.stdin,
        start=1
    ):

        if not linha.strip():

            continue

        try:

            registros.append(
                interpretar_registro_historico(linha)
            )

        except (
            ValueError,
            UnicodeError,
            DecimalException
        ) as erro:

            print(
                f"Erro na linha {numero}: {erro}",
                file=sys.stderr
            )

            return 1

    if not registros:

        print(
            "Nenhum registro recebido.",
            file=sys.stderr
        )

        return 1

    resumo = auditar_historico_precos(
        registros,
        data_referencia
    )

    exibir_relatorio_historico(resumo)

    return (
        0
        if resumo["conciliacao_registros"]
        else 1
    )


if __name__ == "__main__":

    sys.exit(main())