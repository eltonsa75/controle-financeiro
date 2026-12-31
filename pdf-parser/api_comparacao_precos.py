# CI-024.06.06 - API interna de comparação de preços

import hmac
import os

from datetime import date

from fastapi import (
    APIRouter,
    Depends,
    Header,
    HTTPException
)

from comparador_precos import (
    gerar_ranking_precos,
    calcular_economia_potencial
)

from contratos_comparacao_precos import (
    ComparacaoPrecosRequest,
    ComparacaoPrecosResponse,
    RankingPrecoDto,
    EconomiaPotencialDto
)


router = APIRouter(
    prefix="/interno/comparacao-precos",
    tags=["Comparacao de Precos"]
)


# ============================================================
# 1. Autenticação entre serviços
# ============================================================

def validar_token_interno(
    x_internal_token: str | None = Header(default=None)
):

    token_configurado = os.environ.get(
        "CI024_COMPARACAO_INTERNAL_TOKEN"
    )

    if (
        not token_configurado
        or len(token_configurado) < 32
    ):
        raise HTTPException(
            status_code=503,
            detail="servico_interno_nao_configurado"
        )

    if (
        not x_internal_token
        or not hmac.compare_digest(
            x_internal_token.encode("utf-8"),
            token_configurado.encode("utf-8")
        )
    ):
        raise HTTPException(
            status_code=401,
            detail="acesso_interno_nao_autorizado"
        )


# ============================================================
# 2. Localiza uma confirmação direta e não ambígua
# ============================================================

def localizar_confirmacao(
    registro_a,
    registro_b,
    confirmacoes
):

    par_a = (
        registro_a.identificador_produto,
        registro_a.descricao
    )

    par_b = (
        registro_b.identificador_produto,
        registro_b.descricao
    )

    encontradas = []

    for confirmacao in confirmacoes:

        confirmado_a = (
            confirmacao.identificador_a,
            confirmacao.descricao_a
        )

        confirmado_b = (
            confirmacao.identificador_b,
            confirmacao.descricao_b
        )

        if (
            (
                confirmado_a == par_a
                and confirmado_b == par_b
            )
            or
            (
                confirmado_a == par_b
                and confirmado_b == par_a
            )
        ):

            encontradas.append(confirmacao)

    if len(encontradas) != 1:

        return None

    return encontradas[0]


# ============================================================
# 3. Endpoint de análise
# ============================================================

@router.post(
    "/analisar",
    response_model=ComparacaoPrecosResponse,
    dependencies=[Depends(validar_token_interno)]
)
def analisar_comparacao_endpoint(
    request: ComparacaoPrecosRequest
):

    data_referencia = date.fromisoformat(
        request.data_referencia
    )

    registros = [
        registro.converter()
        for registro in request.registros
    ]

    confirmacoes = [
        confirmacao.converter()
        for confirmacao in request.confirmacoes
    ]

    resposta = ComparacaoPrecosResponse(
        status="revisao",
        item_id_referencia=request.item_id_referencia,
        data_referencia=data_referencia,
        total_registros=len(registros)
    )

    # ========================================================
    # 4. Executa o motor de ranking existente
    # ========================================================

    resultado = gerar_ranking_precos(
        registros=registros,
        data_referencia=data_referencia,
        confirmacoes=confirmacoes
    )

    resposta.total_estabelecimentos = (
        resultado["total_estabelecimentos"]
    )

    resposta.total_comparacoes = (
        resultado["total_comparacoes"]
    )

    resposta.motivos = list(
        resultado["motivos"]
    )

    if not resultado["ranking_disponivel"]:

        resposta.status = (
            "invalido"
            if resultado["status"] == "invalido"
            else "revisao"
        )

        return resposta

    # ========================================================
    # 5. Recupera o ranking validado
    # ========================================================

    resposta.ranking = [
        RankingPrecoDto.model_validate(item)
        for item in resultado["ranking"]
    ]

    resposta.status = "classificado"

    resposta.ranking_disponivel = True

    resposta.unidade_base = resultado["unidade_base"]
    resposta.dimensao = resultado["dimensao"]

    # ========================================================
    # 6. Identifica a compra original
    # ========================================================

    registros_por_id = {
        registro.item_id: registro
        for registro in registros
    }

    registro_referencia = registros_por_id[
        request.item_id_referencia
    ]

    # ========================================================
    # 7. Seleciona a alternativa mais barata
    # ========================================================

    alternativa = next(
        (
            item
            for item in resposta.ranking
            if item.item_id != request.item_id_referencia
        ),
        None
    )

    if alternativa is None:

        resposta.motivos.append(
            "alternativa_nao_encontrada"
        )

        return resposta

    registro_alternativo = registros_por_id[
        alternativa.item_id
    ]

    confirmacao = localizar_confirmacao(
        registro_referencia,
        registro_alternativo,
        confirmacoes
    )

    if confirmacao is None:

        resposta.motivos.append(
            "confirmacao_ausente_ou_ambigua"
        )

        return resposta

    # ========================================================
    # 8. Calcula a economia potencial
    # ========================================================

    economia = calcular_economia_potencial(
        registro_referencia=registro_referencia,
        registro_alternativo=registro_alternativo,
        data_referencia=data_referencia,
        confirmacao=confirmacao
    )

    if not economia["economia_disponivel"]:

        resposta.motivos.extend(
            economia["motivos"]
        )

        return resposta

    resposta.economia = EconomiaPotencialDto(
        status=economia["status"],

        item_id_referencia=registro_referencia.item_id,
        item_id_alternativo=registro_alternativo.item_id,

        estabelecimento_referencia=(
            economia["estabelecimento_referencia"]
        ),

        estabelecimento_alternativo=(
            economia["estabelecimento_alternativo"]
        ),

        quantidade_base=economia["quantidade_base"],
        unidade_base=economia["unidade_base"],

        preco_referencia=economia["preco_referencia"],
        preco_alternativo=economia["preco_alternativo"],

        valor_compra_referencia=(
            economia["valor_compra_referencia"]
        ),

        valor_compra_estimado=(
            economia["valor_compra_estimado"]
        ),

        diferenca_financeira=(
            economia["diferenca_financeira"]
        ),

        economia_potencial=economia["economia_potencial"],
        economia_percentual=economia["economia_percentual"],
        custo_adicional=economia["custo_adicional"],

        possui_economia=economia["possui_economia"]
    )

    resposta.economia_disponivel = True

    return resposta