# ============================================================
# COMPRAS INTELIGENTES
# CI-024.05.08 - Auditoria da comparacao entre mercados
# ============================================================

import sys

from collections import Counter
from datetime import date
from decimal import DecimalException
from itertools import combinations

from auditoria_historico_precos import (
    interpretar_registro_historico,
)

from historico_precos import (
    identificar_registro_historico,
)

from confianca_equivalencia import (
    avaliar_equivalencia,
)

from comparador_precos import (
    avaliar_preco_elegivel,
    avaliar_comparabilidade_precos,
)


VERSAO_AUDITORIA_COMPARACAO = "1.0.0"

LIMITE_AMOSTRAS = 10


# ============================================================
# 1. Executa a auditoria
# ============================================================

def auditar_comparacao_precos(
    registros,
    data_referencia
):

    registros = list(registros)

    if type(data_referencia) is not date:

        raise ValueError(
            "Data de referencia invalida."
        )

    contadores = Counter()

    motivos_identificacao = Counter()
    motivos_precos = Counter()
    motivos_comparacao = Counter()

    identificados = []

    precos_elegiveis = {}

    candidatos = []

    revisoes_prioritarias = []

    estabelecimentos = set()

    usuarios = {
        registro.usuario_id
        for registro in registros
    }

    # ========================================================
    # 2. Garante o isolamento dos dados
    # ========================================================

    if len(usuarios) > 1:

        raise ValueError(
            "Auditoria contem usuarios diferentes."
        )

    chaves = set()

    for registro in registros:

        chave = (
            registro.usuario_id,
            registro.item_id,
        )

        if chave in chaves:

            raise ValueError(
                "Auditoria contem itens duplicados."
            )

        chaves.add(chave)

    contadores["registros_recebidos"] = len(registros)

    contadores["compras_recebidas"] = len({
        registro.lancamento_id
        for registro in registros
    })

    # ========================================================
    # 3. Avalia individualmente os registros e precos
    # ========================================================

    for registro in registros:

        identificacao = identificar_registro_historico(
            registro
        )

        if identificacao["identificado"]:

            identificados.append(
                (registro, identificacao)
            )

            estabelecimentos.add(
                identificacao["cnpj_emitente"]
            )

            contadores["registros_identificados"] += 1

        else:

            contadores[
                "registros_nao_identificados"
            ] += 1

            motivos_identificacao.update(
                identificacao["motivos"]
            )

        avaliacao_preco = avaliar_preco_elegivel(
            registro,
            data_referencia
        )

        precos_elegiveis[registro.item_id] = (
            avaliacao_preco["elegivel_preco"]
        )

        if avaliacao_preco["elegivel_preco"]:

            contadores["precos_elegiveis"] += 1

        else:

            contadores["precos_nao_elegiveis"] += 1

            motivos_precos.update(
                avaliacao_preco["motivos"]
            )

    contadores["estabelecimentos_identificados"] = (
        len(estabelecimentos)
    )

    # ========================================================
    # 4. Compara produtos de estabelecimentos distintos
    # ========================================================

    for dados_a, dados_b in combinations(
        identificados,
        2
    ):

        registro_a, identificacao_a = dados_a
        registro_b, identificacao_b = dados_b

        if (
            registro_a.lancamento_id
            == registro_b.lancamento_id
        ):

            continue

        if (
            identificacao_a["cnpj_emitente"]
            == identificacao_b["cnpj_emitente"]
        ):

            continue

        contadores["pares_analisados"] += 1

        if (
            precos_elegiveis[registro_a.item_id]
            and precos_elegiveis[registro_b.item_id]
        ):

            contadores[
                "pares_com_precos_elegiveis"
            ] += 1

        equivalencia = avaliar_equivalencia(
            registro_a.descricao,
            registro_b.descricao
        )

        status = equivalencia["status"]

        if status not in (
            "candidato_equivalente",
            "revisao",
            "diferente",
        ):

            raise ValueError(
                "Status de equivalencia inesperado."
            )

        if equivalencia["equivalencia_confirmada"]:

            raise AssertionError(
                "Equivalencia confirmada sem evidencia."
            )

        contadores[status] += 1

        amostra = {
            "item_id_a": registro_a.item_id,
            "item_id_b": registro_b.item_id,
            "estabelecimento_a": (
                registro_a.estabelecimento
            ),
            "estabelecimento_b": (
                registro_b.estabelecimento
            ),
            "descricao_a": registro_a.descricao,
            "descricao_b": registro_b.descricao,
            "similaridade": (
                equivalencia["similaridade"]
            ),
            "status": status,
            "motivos": equivalencia["motivos"],
        }

        # ====================================================
        # 5. Avalia candidatos no motor de comparacao
        # ====================================================

        if status == "candidato_equivalente":

            candidatos.append(amostra)

            # A base atual nao possui confirmacoes
            # de equivalencia persistidas.
            # Nao devemos fabricar confirmacoes.

            comparacao = avaliar_comparabilidade_precos(
                registro_a=registro_a,
                registro_b=registro_b,
                data_referencia=data_referencia,
                confirmacao=None
            )

            if comparacao["elegivel_comparacao"]:

                raise AssertionError(
                    "Comparacao aprovada sem confirmacao."
                )

            motivos_comparacao.update(
                comparacao["motivos"]
            )

            contadores[
                "candidatos_bloqueados"
            ] += 1

        elif status == "revisao":

            if equivalencia["similaridade"] >= 85:

                revisoes_prioritarias.append(
                    amostra
                )

    # ========================================================
    # 6. Ordena as amostras
    # ========================================================

    candidatos.sort(
        key=lambda item: item["similaridade"],
        reverse=True
    )

    revisoes_prioritarias.sort(
        key=lambda item: item["similaridade"],
        reverse=True
    )

    contadores["revisoes_prioritarias"] = len(
        revisoes_prioritarias
    )

    # ========================================================
    # 7. Concilia os resultados
    # ========================================================

    conciliacao_registros = (
        contadores["registros_identificados"]
        + contadores["registros_nao_identificados"]
        == contadores["registros_recebidos"]
    )

    conciliacao_precos = (
        contadores["precos_elegiveis"]
        + contadores["precos_nao_elegiveis"]
        == contadores["registros_recebidos"]
    )

    conciliacao_pares = (
        contadores["candidato_equivalente"]
        + contadores["revisao"]
        + contadores["diferente"]
        == contadores["pares_analisados"]
    )

    if not all((
        conciliacao_registros,
        conciliacao_precos,
        conciliacao_pares,
    )):

        raise AssertionError(
            "Falha na conciliacao da auditoria."
        )

    return {
        "versao": VERSAO_AUDITORIA_COMPARACAO,
        "data_referencia": data_referencia,
        "contadores": dict(contadores),
        "motivos_identificacao": dict(
            motivos_identificacao
        ),
        "motivos_precos": dict(motivos_precos),
        "motivos_comparacao": dict(
            motivos_comparacao
        ),
        "candidatos": candidatos,
        "revisoes_prioritarias": (
            revisoes_prioritarias
        ),
        "conciliacao_registros": conciliacao_registros,
        "conciliacao_precos": conciliacao_precos,
        "conciliacao_pares": conciliacao_pares,

        # Nesta auditoria nenhuma equivalencia e
        # confirmada sem evidencia persistida.

        "comparacoes_aprovadas": 0,
        "rankings_disponiveis": 0,
        "economias_disponiveis": 0,
        "modo": "somente_leitura",
    }


# ============================================================
# 8. Exibe o relatorio
# ============================================================

def exibir_relatorio_comparacao(resumo):

    contadores = resumo["contadores"]

    print("=" * 80)
    print("CI-024 - AUDITORIA DE COMPARACAO DE PRECOS")
    print("Versao:", resumo["versao"])
    print("Data de referencia:", resumo["data_referencia"])
    print("=" * 80)

    print("\nCOBERTURA DOS DADOS")
    print("-" * 80)

    campos = (
        ("Registros recebidos", "registros_recebidos"),
        ("Compras recebidas", "compras_recebidas"),
        ("Registros identificados", "registros_identificados"),
        ("Registros nao identificados", "registros_nao_identificados"),
        ("Estabelecimentos identificados", "estabelecimentos_identificados"),
        ("Precos elegiveis", "precos_elegiveis"),
        ("Precos nao elegiveis", "precos_nao_elegiveis"),
    )

    for titulo, chave in campos:

        print(f"{titulo}: {contadores.get(chave, 0)}")

    print("\nEQUIVALENCIA ENTRE ESTABELECIMENTOS")
    print("-" * 80)

    campos = (
        ("Pares analisados", "pares_analisados"),
        ("Pares com precos elegiveis", "pares_com_precos_elegiveis"),
        ("Candidatos equivalentes", "candidato_equivalente"),
        ("Pares em revisao", "revisao"),
        ("Produtos diferentes", "diferente"),
        ("Revisoes prioritarias", "revisoes_prioritarias"),
        ("Candidatos bloqueados", "candidatos_bloqueados"),
    )

    for titulo, chave in campos:

        print(f"{titulo}: {contadores.get(chave, 0)}")

    print("\nRESULTADOS DISPONIVEIS")
    print("-" * 80)

    print(
        "Comparacoes aprovadas:",
        resumo["comparacoes_aprovadas"]
    )

    print(
        "Rankings disponiveis:",
        resumo["rankings_disponiveis"]
    )

    print(
        "Economias disponiveis:",
        resumo["economias_disponiveis"]
    )

    secoes = (
        (
            "MOTIVOS DE IDENTIFICACAO",
            "motivos_identificacao"
        ),
        (
            "MOTIVOS DE BLOQUEIO DE PRECOS",
            "motivos_precos"
        ),
        (
            "MOTIVOS DE BLOQUEIO DE COMPARACAO",
            "motivos_comparacao"
        ),
    )

    for titulo, chave in secoes:

        print(f"\n{titulo}")
        print("-" * 80)

        motivos = Counter(resumo[chave])

        for motivo, quantidade in motivos.most_common():

            print(f"{motivo}: {quantidade}")

    print("\nCANDIDATOS EQUIVALENTES")
    print("-" * 80)

    for item in resumo["candidatos"][:LIMITE_AMOSTRAS]:

        print(item)

    print("\nREVISOES PRIORITARIAS")
    print("-" * 80)

    for item in resumo["revisoes_prioritarias"][
        :LIMITE_AMOSTRAS
    ]:

        print(item)

    print("\nCONCILIACAO")
    print("-" * 80)

    print(
        "Registros:",
        "OK" if resumo["conciliacao_registros"] else "FALHA"
    )

    print(
        "Precos:",
        "OK" if resumo["conciliacao_precos"] else "FALHA"
    )

    print(
        "Pares:",
        "OK" if resumo["conciliacao_pares"] else "FALHA"
    )

    print("\nLimites da auditoria:")
    print("- Origem fiscal ainda nao persistida.")
    print("- Equivalencias manuais ainda nao persistidas.")
    print("- Nenhuma confirmacao artificial foi criada.")

    print("\nAUDITORIA CONCLUIDA - SOMENTE LEITURA")
    print("=" * 80)


# ============================================================
# 9. Entrada da auditoria
# ============================================================

def main(argv=None):

    argumentos = (
        sys.argv[1:]
        if argv is None
        else argv
    )

    if len(argumentos) != 1:

        print(
            "Uso: python auditoria_comparacao_precos.py AAAA-MM-DD",
            file=sys.stderr
        )

        return 1

    try:

        data_referencia = date.fromisoformat(
            argumentos[0]
        )

        registros = []

        for numero_linha, linha in enumerate(
            sys.stdin,
            start=1
        ):

            if not linha.strip():

                continue

            try:

                registro = interpretar_registro_historico(
                    linha
                )

            except (
                ValueError,
                TypeError,
                DecimalException
            ) as erro:

                raise ValueError(
                    f"Registro invalido na linha {numero_linha}."
                ) from erro

            registros.append(registro)

        resumo = auditar_comparacao_precos(
            registros,
            data_referencia
        )

        exibir_relatorio_comparacao(resumo)

    except (
        ValueError,
        TypeError,
        DecimalException,
        AssertionError
    ) as erro:

        print(
            f"ERRO NA AUDITORIA: {erro}",
            file=sys.stderr
        )

        return 1

    return 0


if __name__ == "__main__":

    raise SystemExit(main())