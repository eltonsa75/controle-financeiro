# ============================================================
# COMPRAS INTELIGENTES
# CI-024.06.04.02 - API interna de equivalencia de produtos
# ============================================================

from typing import Literal

from fastapi import APIRouter, HTTPException

from pydantic import (
    BaseModel,
    ConfigDict,
    Field,
    field_validator,
)

from confianca_equivalencia import (
    avaliar_equivalencia,
    VERSAO_CONFIANCA_EQUIVALENCIA,
)


VERSAO_CONTRATO_EQUIVALENCIA = "1.0.0"


router = APIRouter(
    prefix="/interno/equivalencias",
    tags=["Equivalencia de Produtos"],
)


# ============================================================
# 1. Contrato de entrada
# ============================================================

class AvaliacaoEquivalenciaRequest(BaseModel):

    model_config = ConfigDict(
        extra="forbid",
        strict=True,
    )

    descricao_a: str = Field(
        min_length=1,
        max_length=255,
    )

    descricao_b: str = Field(
        min_length=1,
        max_length=255,
    )

    @field_validator(
        "descricao_a",
        "descricao_b",
    )
    @classmethod
    def validar_descricao(cls, valor: str) -> str:

        if not valor.strip():

            raise ValueError(
                "A descricao do produto nao pode ser vazia."
            )

        # Preserva a descricao original recebida.
        return valor


# ============================================================
# 2. Contrato de resposta
# ============================================================

class AvaliacaoEquivalenciaResponse(BaseModel):

    model_config = ConfigDict(
        extra="forbid",
        strict=True,
    )

    versao_contrato: Literal["1.0.0"]

    versao_motor: str = Field(
        min_length=1,
        max_length=32,
    )

    status: Literal[
        "candidato_equivalente",
        "revisao",
        "diferente",
    ]

    nivel_confianca: Literal[
        "alta",
        "revisao",
        "incompativel",
    ]

    metodo_confianca: Literal[
        "atributos",
        "descricao_normalizada",
        "descricao_padronizada",
    ]

    equivalencia_confirmada: Literal[False]

    motivos: list[str]

    incompatibilidades: list[str]


# ============================================================
# 3. Endpoint de avaliacao
# ============================================================

@router.post(
    "/avaliar",
    response_model=AvaliacaoEquivalenciaResponse,
)
def avaliar_equivalencia_endpoint(
    requisicao: AvaliacaoEquivalenciaRequest,
):

    # ========================================================
    # 4. Executa o motor de equivalencia existente
    # ========================================================

    resultado = avaliar_equivalencia(
        requisicao.descricao_a,
        requisicao.descricao_b,
    )

    # ========================================================
    # 5. Impede confirmacao automatica pelo motor
    # ========================================================

    if resultado.get("equivalencia_confirmada") is not False:

        raise HTTPException(
            status_code=500,
            detail="Resultado inconsistente do motor de equivalencia.",
        )

    # ========================================================
    # 6. Constroi a resposta versionada
    # ========================================================

    return AvaliacaoEquivalenciaResponse(
        versao_contrato=VERSAO_CONTRATO_EQUIVALENCIA,
        versao_motor=VERSAO_CONFIANCA_EQUIVALENCIA,
        status=resultado["status"],
        nivel_confianca=resultado["nivel_confianca"],
        metodo_confianca=resultado["metodo_confianca"],
        equivalencia_confirmada=False,
        motivos=resultado["motivos"],
        incompatibilidades=resultado["incompatibilidades"],
    )