# ============================================================
# COMPRAS INTELIGENTES
# CI-024.03.07 - Auditoria de precos com dados reais
# ============================================================

import sys

from collections import Counter, defaultdict

from avaliador_precos import avaliar_preco_para_comparacao


VERSAO_AUDITORIA_PRECOS = "1.0.0"

LIMITE_AMOSTRAS = 3


# ============================================================
# 1. Converte os dados recebidos do MySQL
# ============================================================

def interpretar_linha(linha):

    campos = linha.rstrip("\r\n").split("\t")

    if len(campos) != 7:

        raise ValueError(
            "Registro invalido: esperados 7 campos."
        )

    (
        item_id,
        lancamento_id,
        descricao_hex,
        unidade_hex,
        quantidade,
        preco,
        valor_total
    ) = campos

    return {
        "id": int(item_id),
        "lancamento_id": int(lancamento_id),

        "descricao": bytes.fromhex(
            descricao_hex
        ).decode("utf-8"),

        "unidade": bytes.fromhex(
            unidade_hex
        ).decode("utf-8"),

        "quantidade": quantidade,
        "preco_unitario": preco,

        "valor_total": (
            None if valor_total == "NULL"
            else valor_total
        ),
    }


# ============================================================
# 2. Executa a auditoria
# ============================================================

def auditar_precos(itens):

    resumo = {
        "total_itens": 0,
        "com_valor_total": 0,
        "sem_valor_total": 0,
        "precos_normalizados": 0,
        "elegiveis": 0,
        "status": Counter(),
        "confianca": Counter(),
        "origens": Counter(),
        "motivos": Counter(),
        "por_unidade": defaultdict(Counter),
        "amostras": defaultdict(list),
    }

    for item in itens:

        resumo["total_itens"] += 1

        unidade = (
            item["unidade"].strip()
            or "NAO IDENTIFICADA"
        )

        grupo = resumo["por_unidade"][unidade]

        grupo["total"] += 1

        if item["valor_total"] is None:

            resumo["sem_valor_total"] += 1

        else:

            resumo["com_valor_total"] += 1

        # ====================================================
        # A base historica ainda nao possui origem persistida.
        #
        # Nao devemos inventar uma origem fiscal.
        # ====================================================

        resultado = avaliar_preco_para_comparacao(
            descricao=item["descricao"],
            quantidade=item["quantidade"],
            unidade=item["unidade"],
            preco_unitario=item["preco_unitario"],
            valor_total=item["valor_total"],
            origem_valor=None,
            metodo_extracao=None,
            quantidade_refere_embalagem=False
        )

        status = resultado["status"]

        resumo["status"][status] += 1

        grupo[status] += 1

        resumo["confianca"][
            resultado["nivel_confianca"]
        ] += 1

        origem = (
            resultado["origem_valor"]
            or "nao_verificada"
        )

        resumo["origens"][origem] += 1

        # ====================================================
        # Distingue normalizacao de elegibilidade
        # ====================================================

        if resultado["normalizacao"]["identificado"]:

            resumo["precos_normalizados"] += 1

            grupo["normalizados"] += 1

        if resultado["elegivel_comparacao"]:

            resumo["elegiveis"] += 1

            grupo["elegiveis"] += 1

        # ====================================================
        # Registra os motivos de bloqueio
        # ====================================================

        for motivo in resultado["motivos"]:

            resumo["motivos"][motivo] += 1

            amostras = resumo["amostras"][motivo]

            if len(amostras) < LIMITE_AMOSTRAS:

                amostras.append({
                    "id": item["id"],
                    "lancamento_id": item["lancamento_id"],
                    "descricao": item["descricao"],
                    "quantidade": item["quantidade"],
                    "unidade": item["unidade"],
                    "preco": item["preco_unitario"],
                    "valor_total": item["valor_total"],
                    "preco_padronizado": (
                        resultado["preco_padronizado"]
                    ),
                    "diferenca_financeira": (
                        resultado["confianca"][
                            "diferenca_financeira"
                        ]
                    ),
                })

    return resumo


# ============================================================
# 3. Exibe os indicadores
# ============================================================

def exibir_relatorio(resumo):

    total = resumo["total_itens"]

    print("=" * 80)
    print("CI-024 - AUDITORIA DE PRECOS")
    print(f"Versao: {VERSAO_AUDITORIA_PRECOS}")
    print("=" * 80)

    print(f"Total de itens: {total}")

    print(
        f"Com ValorTotal: "
        f"{resumo['com_valor_total']}"
    )

    print(
        f"Sem ValorTotal: "
        f"{resumo['sem_valor_total']}"
    )

    print(
        f"Precos normalizados: "
        f"{resumo['precos_normalizados']}"
    )

    print(
        f"Precos elegiveis: "
        f"{resumo['elegiveis']}"
    )

    if total > 0:

        cobertura = (
            resumo["precos_normalizados"]
            / total
            * 100
        )

        print(
            f"Cobertura da normalizacao de precos: "
            f"{cobertura:.2f}%"
        )

    print("\nSTATUS")
    print("-" * 80)

    for status, quantidade in resumo["status"].most_common():

        print(f"{status}: {quantidade}")

    print("\nNIVEIS DE CONFIANCA")
    print("-" * 80)

    for nivel, quantidade in resumo["confianca"].most_common():

        print(f"{nivel}: {quantidade}")

    print("\nORIGEM DOS VALORES")
    print("-" * 80)

    for origem, quantidade in resumo["origens"].most_common():

        print(f"{origem}: {quantidade}")

    print("\nRESULTADOS POR UNIDADE")
    print("-" * 80)

    for unidade, dados in sorted(
        resumo["por_unidade"].items()
    ):

        print(
            f"{unidade:5} | "
            f"Total: {dados['total']:3} | "
            f"Normalizados: {dados['normalizados']:3} | "
            f"Elegiveis: {dados['elegiveis']:3} | "
            f"Revisao: {dados['revisao']:3} | "
            f"Invalidos: {dados['invalido']:3}"
        )

    print("\nMOTIVOS DE BLOQUEIO")
    print("-" * 80)

    for motivo, quantidade in resumo["motivos"].most_common():

        print(f"{motivo}: {quantidade}")

    print("\nAMOSTRAS PARA REVISAO")
    print("-" * 80)

    for motivo, amostras in resumo["amostras"].items():

        print(f"\nMotivo: {motivo}")

        for item in amostras:

            print(item)

    print("\n" + "=" * 80)
    print("AUDITORIA CONCLUIDA - SOMENTE LEITURA")
    print("=" * 80)


# ============================================================
# 4. Entrada dos dados via STDIN
# ============================================================

def main():

    itens = []

    for numero, linha in enumerate(sys.stdin, start=1):

        if not linha.strip():

            continue

        try:

            itens.append(
                interpretar_linha(linha)
            )

        except (ValueError, UnicodeError) as erro:

            print(
                f"Erro na linha {numero}: {erro}",
                file=sys.stderr
            )

            return 1

    if not itens:

        print(
            "Nenhum registro recebido para auditoria.",
            file=sys.stderr
        )

        return 1

    resumo = auditar_precos(itens)

    exibir_relatorio(resumo)

    return 0


if __name__ == "__main__":

    sys.exit(main())