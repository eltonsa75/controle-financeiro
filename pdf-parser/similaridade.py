
from rapidfuzz import fuzz

from normalizador import normalizar_produto
from referencias import obter_referencias


VERSAO_SIMILARIDADE = "1.0.0"

LIMITE_AUTOMATICO = 95.0
LIMITE_REVISAO = 85.0
MARGEM_MINIMA = 10.0

REFERENCIAS = obter_referencias()


def calcular_similaridade(descricao, referencia):
    if not descricao or not referencia:
        return 0.0

    ratio = fuzz.ratio(descricao, referencia)
    token_sort = fuzz.token_sort_ratio(
        descricao,
        referencia
    )

    return max(ratio, token_sort)


def resultado_vazio():
    return {
        "categoria": "Outros",
        "categoria_sugerida": None,
        "similaridade": 0.0,
        "referencia": None,
        "categoria_concorrente": None,
        "similaridade_concorrente": 0.0,
        "margem": None,
        "status": "nao_identificado",
        "metodo": "similaridade",
    }


def classificar_por_similaridade(descricao):
    descricao_normalizada = normalizar_produto(descricao)

    if not descricao_normalizada or not REFERENCIAS:
        return resultado_vazio()

    melhores_por_categoria = {}

    for referencia in REFERENCIAS:
        categoria = referencia["categoria"]

        pontuacao = calcular_similaridade(
            descricao_normalizada,
            referencia["descricao_normalizada"]
        )

        melhor_atual = melhores_por_categoria.get(categoria)

        if (
            melhor_atual is None
            or pontuacao > melhor_atual["similaridade"]
        ):
            melhores_por_categoria[categoria] = {
                "categoria": categoria,
                "referencia": referencia["descricao"],
                "similaridade": pontuacao,
            }

    candidatos = sorted(
        melhores_por_categoria.values(),
        key=lambda item: item["similaridade"],
        reverse=True
    )

    melhor = candidatos[0]

    concorrente = (
        candidatos[1]
        if len(candidatos) > 1
        else None
    )

    pontuacao = melhor["similaridade"]

    pontuacao_concorrente = (
        concorrente["similaridade"]
        if concorrente
        else 0.0
    )

    margem = pontuacao - pontuacao_concorrente

    categoria_final = "Outros"
    categoria_sugerida = None
    status = "nao_identificado"

    if pontuacao >= LIMITE_REVISAO:
        categoria_sugerida = melhor["categoria"]

        if margem < MARGEM_MINIMA:
            status = "ambiguo"

        elif pontuacao >= LIMITE_AUTOMATICO:
            categoria_final = melhor["categoria"]
            status = "automatico"

        else:
            status = "revisao"

    return {
        "categoria": categoria_final,
        "categoria_sugerida": categoria_sugerida,
        "similaridade": round(pontuacao, 2),
        "referencia": melhor["referencia"],
        "categoria_concorrente": (
            concorrente["categoria"]
            if concorrente
            else None
        ),
        "similaridade_concorrente": round(
            pontuacao_concorrente, 2
        ),
        "margem": round(margem, 2),
        "status": status,
        "metodo": "similaridade",
    }
