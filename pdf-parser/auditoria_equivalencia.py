# ============================================================
# COMPRAS INTELIGENTES
# CI-024 - Auditoria de equivalencia com dados reais
# ============================================================

import sys

from collections import Counter
from itertools import combinations

from confianca_equivalencia import avaliar_equivalencia


def carregar_produtos():

    produtos = []

    for linha in sys.stdin:

        linha = linha.strip()

        if not linha:
            continue

        campos = linha.split("\t")

        if len(campos) != 4:
            raise ValueError(
                "Registro de auditoria invalido."
            )

        item_id, lancamento_id, cnpj, descricao_hex = campos

        descricao = bytes.fromhex(
            descricao_hex
        ).decode("utf-8")

        produtos.append({
            "id": int(item_id),
            "lancamento_id": int(lancamento_id),
            "cnpj": cnpj,
            "descricao": descricao,
        })

    return produtos


def executar_auditoria():

    produtos = carregar_produtos()

    contadores = Counter()

    candidatos = []
    revisoes_prioritarias = []

    for produto_a, produto_b in combinations(produtos, 2):

        # Compara apenas compras distintas.
        if (
            produto_a["lancamento_id"]
            == produto_b["lancamento_id"]
        ):
            continue

        # Compara apenas emitentes distintos.
        if produto_a["cnpj"] == produto_b["cnpj"]:
            continue

        resultado = avaliar_equivalencia(
            produto_a["descricao"],
            produto_b["descricao"]
        )

        contadores["comparacoes"] += 1
        contadores[resultado["status"]] += 1

        registro = {
            "id_a": produto_a["id"],
            "id_b": produto_b["id"],
            "descricao_a": produto_a["descricao"],
            "descricao_b": produto_b["descricao"],
            "similaridade": resultado["similaridade"],
            "status": resultado["status"],
            "motivos": resultado["motivos"],
        }

        if resultado["equivalencia_confirmada"]:

            raise AssertionError(
                "Equivalencia confirmada sem validacao."
            )

        if resultado["status"] == "candidato_equivalente":

            candidatos.append(registro)

        elif (
            resultado["status"] == "revisao"
            and resultado["similaridade"] >= 85
        ):

            revisoes_prioritarias.append(registro)

    print("\n" + "=" * 80)
    print("CI-024 - AUDITORIA DE EQUIVALENCIA")
    print("=" * 80)

    print("Total de itens:", len(produtos))

    print(
        "Comparacoes realizadas:",
        contadores["comparacoes"]
    )

    print(
        "Candidatos equivalentes:",
        contadores["candidato_equivalente"]
    )

    print(
        "Produtos em revisao:",
        contadores["revisao"]
    )

    print(
        "Produtos diferentes:",
        contadores["diferente"]
    )

    print(
        "Revisoes prioritarias:",
        len(revisoes_prioritarias)
    )

    print("\nCANDIDATOS EQUIVALENTES")
    print("-" * 80)

    for registro in candidatos:

        print(registro)

    print("\nREVISOES PRIORITARIAS")
    print("-" * 80)

    revisoes_prioritarias.sort(
        key=lambda item: item["similaridade"],
        reverse=True
    )

    for registro in revisoes_prioritarias[:20]:

        print(registro)


if __name__ == "__main__":

    executar_auditoria()