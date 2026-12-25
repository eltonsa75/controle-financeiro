# ============================================================
# COMPRAS INTELIGENTES
# CI-024.04 - Historico de precos por supermercado
# ============================================================

import re

from dataclasses import dataclass
from datetime import datetime
from decimal import Decimal

from identificador import (
    normalizar_cnpj,
    validar_cnpj,
)


VERSAO_HISTORICO_PRECOS = "1.0.0"


# ============================================================
# CI-024.04.02 - Modelo de registro historico
# ============================================================

@dataclass(frozen=True, slots=True, kw_only=True)
class RegistroHistoricoPreco:

    # ========================================================
    # 1. Identificacao do registro e do usuario
    # ========================================================

    item_id: int

    lancamento_id: int

    usuario_id: str

    # ========================================================
    # 2. Identificacao do estabelecimento
    # ========================================================

    estabelecimento: str

    cnpj_emitente: str | None = None

    data_emissao: datetime

    # ========================================================
    # 3. Identificacao do produto
    # ========================================================

    descricao: str

    descricao_normalizada: str | None = None

    codigo_produto: str | None = None

    identificador_produto: str | None = None

    # ========================================================
    # 4. Dados financeiros originais
    # ========================================================

    quantidade: Decimal

    unidade: str

    preco_unitario: Decimal

    valor_total: Decimal | None = None

    # ========================================================
    # 5. Rastreabilidade financeira
    # ========================================================

    origem_valor: str | None = None

    metodo_extracao: str | None = None

    # ========================================================
    # 6. Confirmacao de embalagem
    # ========================================================

    quantidade_refere_embalagem: bool = False

 # ============================================================
# CI-024.04.03 - Identificacao segura do historico
# ============================================================

def identificar_registro_historico(
    registro: RegistroHistoricoPreco
):

    resultado = {
        "identificado": False,
        "status": "revisao",
        "usuario_id": registro.usuario_id,
        "cnpj_emitente": None,
        "codigo_produto": None,
        "identificador_produto": None,
        "chave_historico": None,
        "motivos": [],
    }

    motivos = resultado["motivos"]

    # ========================================================
    # 1. Valida a identificacao do registro
    # ========================================================

    if (
        type(registro.item_id) is not int
        or registro.item_id <= 0
    ):

        motivos.append("item_id_invalido")

    if (
        type(registro.lancamento_id) is not int
        or registro.lancamento_id <= 0
    ):

        motivos.append("lancamento_id_invalido")

    # ========================================================
    # 2. Valida a identidade do usuario
    # ========================================================

    if (
        not isinstance(registro.usuario_id, str)
        or not registro.usuario_id.strip()
        or registro.usuario_id != registro.usuario_id.strip()
    ):

        motivos.append("usuario_id_invalido")

    # ========================================================
    # 3. Valida a data da compra
    # ========================================================

    if not isinstance(registro.data_emissao, datetime):

        motivos.append("data_emissao_invalida")

    # ========================================================
    # 4. Valida o CNPJ do estabelecimento
    # ========================================================

    cnpj = None

    if (
        not isinstance(registro.cnpj_emitente, str)
        or not registro.cnpj_emitente.strip()
    ):

        motivos.append("cnpj_ausente")

    else:

        cnpj_normalizado = normalizar_cnpj(
            registro.cnpj_emitente
        )

        if not validar_cnpj(cnpj_normalizado):

            motivos.append("cnpj_invalido")

        else:

            cnpj = cnpj_normalizado

    resultado["cnpj_emitente"] = cnpj

    # ========================================================
    # 5. Valida o codigo comercial do produto
    #
    # Preserva zeros a esquerda e caracteres originais.
    # ========================================================

    codigo = None

    if (
        not isinstance(registro.codigo_produto, str)
        or not registro.codigo_produto.strip()
    ):

        motivos.append("codigo_produto_ausente")

    else:

        codigo_informado = (
            registro.codigo_produto.strip()
        )

        if not re.fullmatch(
            r"[A-Za-z0-9._/\-]{1,100}",
            codigo_informado
        ):

            motivos.append("codigo_produto_invalido")

        else:

            codigo = codigo_informado

    resultado["codigo_produto"] = codigo

    # ========================================================
    # 6. Valida o identificador composto
    # ========================================================

    identificador = None

    if (
        not isinstance(
            registro.identificador_produto,
            str
        )
        or not registro.identificador_produto.strip()
    ):

        motivos.append(
            "identificador_produto_ausente"
        )

    else:

        identificador = (
            registro.identificador_produto.strip()
        )

        if len(identificador) > 115:

            motivos.append(
                "identificador_produto_invalido"
            )

        elif cnpj is not None and codigo is not None:

            identificador_esperado = (
                f"{cnpj}:{codigo}"
            )

            if identificador != identificador_esperado:

                motivos.append(
                    "identificador_produto_inconsistente"
                )

    resultado["identificador_produto"] = identificador

    # ========================================================
    # 7. Bloqueia registros com inconsistencias
    # ========================================================

    if motivos:

        return resultado

    # ========================================================
    # 8. Cria a chave do historico
    # ========================================================

    resultado.update({
        "identificado": True,
        "status": "identificado",

        "chave_historico": (
            registro.usuario_id,
            cnpj,
            identificador,
        ),
    })

    return resultado   

# ============================================================
# CI-024.04.03 - Agrupamento do historico de compras
# ============================================================

def agrupar_historico_por_estabelecimento(registros):

    resultado = {
        "total_registros": 0,
        "total_identificados": 0,
        "total_revisao": 0,
        "total_grupos": 0,
        "grupos": {},
        "em_revisao": [],
    }

    for registro in registros:

        resultado["total_registros"] += 1

        identificacao = identificar_registro_historico(
            registro
        )

        # ====================================================
        # Registros sem identificacao confiavel
        # ====================================================

        if not identificacao["identificado"]:

            resultado["total_revisao"] += 1

            resultado["em_revisao"].append({
                "registro": registro,
                "identificacao": identificacao,
            })

            continue

        # ====================================================
        # Registros identificados
        # ====================================================

        chave = identificacao["chave_historico"]

        if chave not in resultado["grupos"]:

            resultado["grupos"][chave] = []

        resultado["grupos"][chave].append(
            registro
        )

        resultado["total_identificados"] += 1

    # ========================================================
    # Ordena os registros por data e identificadores
    # ========================================================

    for grupo in resultado["grupos"].values():

        grupo.sort(
            key=lambda registro: (
                registro.data_emissao,
                registro.lancamento_id,
                registro.item_id,
            )
        )

    resultado["total_grupos"] = len(
        resultado["grupos"]
    )

    return resultado