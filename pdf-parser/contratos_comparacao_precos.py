# CI-024.06.06 - Contrato de integração da comparação de preços

from datetime import date, datetime
from decimal import Decimal, InvalidOperation
from typing import Literal

from pydantic import (
    BaseModel,
    ConfigDict,
    Field,
    field_validator,
    model_validator,
)

from historico_precos import RegistroHistoricoPreco
from comparador_precos import ConfirmacaoEquivalencia


VERSAO_CONTRATO_COMPARACAO = "1.0.0"

LIMITE_REGISTROS = 20
LIMITE_CONFIRMACOES = 190


def validar_decimal(valor: str) -> str:

    try:
        numero = Decimal(valor)
    except (InvalidOperation, ValueError):
        raise ValueError("valor_decimal_invalido")

    if not numero.is_finite():
        raise ValueError("valor_decimal_nao_finito")

    return valor


def validar_data_hora(valor: str) -> str:

    try:
        data = datetime.fromisoformat(valor)
    except ValueError:
        raise ValueError("data_hora_invalida")

    if data.tzinfo is not None:
        raise ValueError("data_hora_com_fuso")

    return valor


class ContratoBase(BaseModel):

    model_config = ConfigDict(
        extra="forbid",
        strict=True
    )


# ============================================================
# 1. Registro histórico de preço
# ============================================================

class RegistroComparacaoDto(ContratoBase):

    item_id: int = Field(gt=0)
    lancamento_id: int = Field(gt=0)

    usuario_id: str = Field(
        min_length=1,
        max_length=128
    )

    estabelecimento: str | None = Field(
        max_length=500
    )

    cnpj_emitente: str | None = Field(
        max_length=14
    )

    data_emissao: str = Field(max_length=32)

    descricao: str | None = Field(max_length=255)
    descricao_normalizada: str | None = Field(max_length=255)

    codigo_produto: str | None = Field(max_length=100)
    identificador_produto: str | None = Field(max_length=115)

    quantidade: str = Field(max_length=64)
    unidade: str | None = Field(max_length=50)

    preco_unitario: str = Field(max_length=64)
    valor_total: str | None = Field(max_length=64)

    origem_valor: str | None = Field(max_length=32)
    metodo_extracao: str | None = Field(max_length=40)

    quantidade_refere_embalagem: Literal[False] = False

    @field_validator(
        "quantidade",
        "preco_unitario",
        "valor_total"
    )
    @classmethod
    def validar_valores(cls, valor):

        if valor is None:
            return None

        return validar_decimal(valor)

    @field_validator("data_emissao")
    @classmethod
    def validar_emissao(cls, valor):

        return validar_data_hora(valor)

    def converter(self) -> RegistroHistoricoPreco:

        return RegistroHistoricoPreco(
            item_id=self.item_id,
            lancamento_id=self.lancamento_id,
            usuario_id=self.usuario_id,
            estabelecimento=self.estabelecimento,
            cnpj_emitente=self.cnpj_emitente,
            data_emissao=datetime.fromisoformat(
                self.data_emissao
            ),
            descricao=self.descricao,
            descricao_normalizada=self.descricao_normalizada,
            codigo_produto=self.codigo_produto,
            identificador_produto=self.identificador_produto,
            quantidade=Decimal(self.quantidade),
            unidade=self.unidade,
            preco_unitario=Decimal(self.preco_unitario),
            valor_total=(
                Decimal(self.valor_total)
                if self.valor_total is not None
                else None
            ),
            origem_valor=self.origem_valor,
            metodo_extracao=self.metodo_extracao,
            quantidade_refere_embalagem=False
        )


# ============================================================
# 2. Confirmação de equivalência auditada
# ============================================================

class ConfirmacaoComparacaoDto(ContratoBase):

    equivalencia_id: int = Field(gt=0)
    versao: int = Field(ge=2)

    usuario_id: str = Field(min_length=1, max_length=128)

    identificador_a: str = Field(min_length=1, max_length=115)
    descricao_a: str = Field(min_length=1, max_length=255)

    identificador_b: str = Field(min_length=1, max_length=115)
    descricao_b: str = Field(min_length=1, max_length=255)

    revisor_id: str = Field(min_length=1, max_length=128)
    referencia: str = Field(min_length=1, max_length=500)

    data_confirmacao: str = Field(max_length=32)

    metodo: Literal["revisao_manual"]
    versao_motor: Literal["1.0.0"]

    @field_validator("data_confirmacao")
    @classmethod
    def validar_confirmacao(cls, valor):

        return validar_data_hora(valor)

    @model_validator(mode="after")
    def validar_auditoria(self):

        if self.usuario_id != self.revisor_id:
            raise ValueError("revisor_invalido")

        referencia_esperada = (
            f"equivalencia:{self.equivalencia_id}"
            f":versao:{self.versao}"
        )

        if self.referencia != referencia_esperada:
            raise ValueError("referencia_auditoria_invalida")

        return self

    def converter(self) -> ConfirmacaoEquivalencia:

        return ConfirmacaoEquivalencia(
            usuario_id=self.usuario_id,
            identificador_a=self.identificador_a,
            descricao_a=self.descricao_a,
            identificador_b=self.identificador_b,
            descricao_b=self.descricao_b,
            revisor_id=self.revisor_id,
            referencia=self.referencia,
            data_confirmacao=datetime.fromisoformat(
                self.data_confirmacao
            ),
            metodo=self.metodo
        )


# ============================================================
# 3. Requisição de comparação
# ============================================================

class ComparacaoPrecosRequest(ContratoBase):

    versao_contrato: Literal["1.0.0"]

    usuario_id: str = Field(
        min_length=1,
        max_length=128
    )

    item_id_referencia: int = Field(gt=0)

    data_referencia: str = Field(
        pattern=r"^\d{4}-\d{2}-\d{2}$"
    )

    registros: list[RegistroComparacaoDto] = Field(
        min_length=1,
        max_length=LIMITE_REGISTROS
    )

    confirmacoes: list[ConfirmacaoComparacaoDto] = Field(
        max_length=LIMITE_CONFIRMACOES
    )

    @field_validator("data_referencia")
    @classmethod
    def validar_data_referencia(cls, valor):

        try:
            date.fromisoformat(valor)
        except ValueError:
            raise ValueError("data_referencia_invalida")

        return valor

    @model_validator(mode="after")
    def validar_consistencia(self):

        if (
            not self.usuario_id.strip()
            or self.usuario_id != self.usuario_id.strip()
        ):
            raise ValueError("usuario_invalido")

        if any(
            registro.usuario_id != self.usuario_id
            for registro in self.registros
        ):
            raise ValueError("registros_de_usuarios_diferentes")

        if any(
            confirmacao.usuario_id != self.usuario_id
            for confirmacao in self.confirmacoes
        ):
            raise ValueError("confirmacoes_de_usuarios_diferentes")

        ids = [
            registro.item_id
            for registro in self.registros
        ]

        if len(ids) != len(set(ids)):
            raise ValueError("itens_duplicados")

        if self.item_id_referencia not in ids:
            raise ValueError("item_referencia_nao_encontrado")

        return self

    # ============================================================
# 4. Registro do ranking de preços
# ============================================================

class RankingPrecoDto(ContratoBase):

    posicao: int = Field(gt=0)

    cnpj_emitente: str
    estabelecimento: str | None

    identificador_produto: str
    descricao: str | None

    item_id: int
    lancamento_id: int

    data_emissao: datetime

    preco_padronizado: Decimal
    unidade_base: str
    dimensao: str

    idade_preco_dias: int = Field(ge=0)


# ============================================================
# 5. Resultado da economia potencial
# ============================================================

class EconomiaPotencialDto(ContratoBase):

    status: Literal[
        "economia_identificada",
        "custo_adicional",
        "precos_equivalentes"
    ]

    item_id_referencia: int
    item_id_alternativo: int

    estabelecimento_referencia: str | None
    estabelecimento_alternativo: str | None

    quantidade_base: Decimal
    unidade_base: str

    preco_referencia: Decimal
    preco_alternativo: Decimal

    valor_compra_referencia: Decimal
    valor_compra_estimado: Decimal

    diferenca_financeira: Decimal

    economia_potencial: Decimal
    economia_percentual: Decimal
    custo_adicional: Decimal

    possui_economia: bool


# ============================================================
# 6. Resposta da comparação de preços
# ============================================================

class ComparacaoPrecosResponse(ContratoBase):

    versao_contrato: Literal["1.0.0"] = "1.0.0"

    versao_motor: Literal["1.0.0"] = "1.0.0"

    status: Literal[
        "classificado",
        "revisao",
        "invalido"
    ]

    item_id_referencia: int

    data_referencia: date

    ranking_disponivel: bool = False

    economia_disponivel: bool = False

    preco_atual_confirmado: Literal[False] = False

    total_registros: int = Field(ge=0)

    total_estabelecimentos: int = Field(
        default=0,
        ge=0
    )

    total_comparacoes: int = Field(
        default=0,
        ge=0
    )

    unidade_base: str | None = None
    dimensao: str | None = None

    ranking: list[RankingPrecoDto] = Field(
        default_factory=list
    )

    economia: EconomiaPotencialDto | None = None

    motivos: list[str] = Field(
        default_factory=list
    )

    limitacoes: list[str] = Field(
        default_factory=lambda: [
            "precos_historicos_observados",
            "disponibilidade_nao_verificada",
            "descontos_globais_nao_considerados"
        ]
    )