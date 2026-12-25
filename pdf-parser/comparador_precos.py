# ============================================================
# COMPRAS INTELIGENTES
# CI-024.05 - Comparacao de precos entre supermercados
# ============================================================

from dataclasses import dataclass
from datetime import date, datetime
from itertools import combinations

from decimal import (
    Decimal,
    DecimalException,
    ROUND_HALF_UP,
    localcontext,
)

from avaliador_precos import avaliar_preco_para_comparacao

from historico_precos import (
    RegistroHistoricoPreco,
    identificar_registro_historico,
)

from confianca_equivalencia import avaliar_equivalencia




VERSAO_COMPARADOR_PRECOS = "1.0.0"

LIMITE_DIAS_PRECO_RECENTE = 30

LIMITE_INTERVALO_COMPARACAO_DIAS = 7

LIMITE_DIAS_CONFIANCA_ALTA = 7

LIMITE_INTERVALO_CONFIANCA_ALTA = 3


# ============================================================
# CI-024.05.01 - Confirmacao de equivalencia
# ============================================================

@dataclass(frozen=True, slots=True, kw_only=True)
class ConfirmacaoEquivalencia:

    usuario_id: str

    identificador_a: str

    identificador_b: str

    descricao_a: str

    descricao_b: str

    revisor_id: str

    referencia: str

    data_confirmacao: datetime

    metodo: str = "revisao_manual"


# ============================================================
# CI-024.05.01 - Validacao da identidade para comparacao
# ============================================================

def avaliar_identidade_comparacao(
    registro_a: RegistroHistoricoPreco,
    registro_b: RegistroHistoricoPreco,
    confirmacao: ConfirmacaoEquivalencia | None = None
):

    resultado = {
        "versao": VERSAO_COMPARADOR_PRECOS,
        "status": "revisao",
        "equivalencia_confirmada": False,
        "elegivel_identidade": False,
        "identificacao_a": None,
        "identificacao_b": None,
        "equivalencia": None,
        "motivos": [],
    }

    motivos = resultado["motivos"]

    # ========================================================
    # 1. Valida a identificacao dos produtos
    # ========================================================

    identificacao_a = identificar_registro_historico(
        registro_a
    )

    identificacao_b = identificar_registro_historico(
        registro_b
    )

    resultado["identificacao_a"] = identificacao_a

    resultado["identificacao_b"] = identificacao_b

    if not identificacao_a["identificado"]:

        motivos.append("produto_a_nao_identificado")

    if not identificacao_b["identificado"]:

        motivos.append("produto_b_nao_identificado")

    if motivos:

        return resultado

    # ========================================================
    # 2. Protege o isolamento entre usuarios
    # ========================================================

    if registro_a.usuario_id != registro_b.usuario_id:

        resultado["status"] = "invalido"

        motivos.append("usuarios_diferentes")

        return resultado

    # ========================================================
    # 3. Exige estabelecimentos distintos
    # ========================================================

    if (
        identificacao_a["cnpj_emitente"]
        == identificacao_b["cnpj_emitente"]
    ):

        resultado["status"] = "invalido"

        motivos.append("mesmo_estabelecimento")

        return resultado

    # ========================================================
    # 4. Valida as descricoes
    # ========================================================

    if (
        not isinstance(registro_a.descricao, str)
        or not registro_a.descricao.strip()
        or not isinstance(registro_b.descricao, str)
        or not registro_b.descricao.strip()
    ):

        motivos.append("descricao_produto_ausente")

        return resultado

    # ========================================================
    # 5. Reutiliza o motor de equivalencia
    # ========================================================

    equivalencia = avaliar_equivalencia(
        registro_a.descricao,
        registro_b.descricao
    )

    resultado["equivalencia"] = equivalencia

    if equivalencia["incompatibilidades"]:

        resultado["status"] = "incompativel"

        motivos.extend(
            equivalencia["incompatibilidades"]
        )

        return resultado

    if (
        equivalencia["status"] != "candidato_equivalente"
        or equivalencia["nivel_confianca"] != "alta"
    ):

        motivos.append("equivalencia_requer_revisao")

        return resultado

    # ========================================================
    # 6. Similaridade nao comprova a equivalencia
    # ========================================================

    if confirmacao is None:

        motivos.append("equivalencia_nao_confirmada")

        return resultado

    if not isinstance(
        confirmacao,
        ConfirmacaoEquivalencia
    ):

        resultado["status"] = "invalido"

        motivos.append("confirmacao_invalida")

        return resultado

    # ========================================================
    # 7. Valida os metadados da confirmacao
    # ========================================================

    if (
        confirmacao.metodo != "revisao_manual"
        or not isinstance(confirmacao.revisor_id, str)
        or not confirmacao.revisor_id.strip()
        or not isinstance(confirmacao.referencia, str)
        or not confirmacao.referencia.strip()
        or not isinstance(
            confirmacao.data_confirmacao,
            datetime
        )
    ):

        motivos.append("confirmacao_sem_evidencia")

        return resultado

    if confirmacao.usuario_id != registro_a.usuario_id:

        resultado["status"] = "invalido"

        motivos.append("confirmacao_usuario_incompativel")

        return resultado

    # ========================================================
    # 8. Vincula a confirmacao ao par exato de produtos
    #
    # A descricao original tambem deve corresponder.
    # Isso evita reutilizar automaticamente uma confirmacao
    # quando o cadastro comercial do produto mudar.
    # ========================================================

    par_atual = {
        (
            identificacao_a["identificador_produto"],
            registro_a.descricao,
        ),
        (
            identificacao_b["identificador_produto"],
            registro_b.descricao,
        ),
    }

    par_confirmado = [
        (
            confirmacao.identificador_a,
            confirmacao.descricao_a,
        ),
        (
            confirmacao.identificador_b,
            confirmacao.descricao_b,
        ),
    ]

    if not all(
        isinstance(campo, str)
        for produto in par_confirmado
        for campo in produto
    ):

        motivos.append("confirmacao_produtos_invalidos")

        return resultado

    if par_atual != set(par_confirmado):

        motivos.append("confirmacao_produtos_incompativeis")

        return resultado

    # ========================================================
    # 9. Aprova a identidade dos produtos
    #
    # A aprovacao financeira sera realizada separadamente.
    # ========================================================

    resultado.update({
        "status": "identidade_aprovada",
        "equivalencia_confirmada": True,
        "elegivel_identidade": True,
    })

    return resultado

# ============================================================
# CI-024.05.02 - Selecao de precos elegiveis
# ============================================================

def avaliar_preco_elegivel(registro, data_referencia):

    resultado = {
        "status": "revisao",
        "elegivel_preco": False,
        "identificacao": None,
        "avaliacao_preco": None,
        "idade_preco_dias": None,
        "preco_padronizado": None,
        "unidade_base": None,
        "dimensao": None,
        "motivos": [],
    }

    motivos = resultado["motivos"]

    # ========================================================
    # 1. Valida o registro historico
    # ========================================================

    if not isinstance(registro, RegistroHistoricoPreco):

        resultado["status"] = "invalido"
        motivos.append("registro_invalido")

        return resultado

    identificacao = identificar_registro_historico(
        registro
    )

    resultado["identificacao"] = identificacao

    if not identificacao["identificado"]:

        motivos.append("produto_nao_identificado")

        return resultado

    # ========================================================
    # 2. Valida a data de referencia
    # ========================================================

    if type(data_referencia) is not date:

        resultado["status"] = "invalido"
        motivos.append("data_referencia_invalida")

        return resultado

    if not isinstance(registro.data_emissao, datetime):

        resultado["status"] = "invalido"
        motivos.append("data_emissao_invalida")

        return resultado

    if registro.data_emissao.tzinfo is not None:

        resultado["status"] = "invalido"
        motivos.append("data_emissao_com_fuso_horario")

        return resultado

    # ========================================================
    # 3. Verifica a atualidade do preco
    # ========================================================

    idade = (
        data_referencia
        - registro.data_emissao.date()
    ).days

    resultado["idade_preco_dias"] = idade

    if idade < 0:

        resultado["status"] = "invalido"
        motivos.append("compra_com_data_futura")

        return resultado

    if idade > LIMITE_DIAS_PRECO_RECENTE:

        motivos.append("preco_desatualizado")

        return resultado

    # ========================================================
    # 4. Avalia a normalizacao e confianca financeira
    # ========================================================

    avaliacao = avaliar_preco_para_comparacao(
        descricao=registro.descricao,
        quantidade=registro.quantidade,
        unidade=registro.unidade,
        preco_unitario=registro.preco_unitario,
        valor_total=registro.valor_total,
        origem_valor=registro.origem_valor,
        metodo_extracao=registro.metodo_extracao,
        quantidade_refere_embalagem=(
            registro.quantidade_refere_embalagem
        ),
    )

    resultado["avaliacao_preco"] = avaliacao

    if not avaliacao["elegivel_comparacao"]:

        motivos.append("preco_nao_validado")

        return resultado

    # ========================================================
    # 5. Exige origem fiscal e confianca elevada
    # ========================================================

    if registro.origem_valor != "fiscal_extraido":

        motivos.append("origem_fiscal_nao_confirmada")

        return resultado

    if avaliacao["nivel_confianca"] != "alta":

        motivos.append("confianca_financeira_insuficiente")

        return resultado

    # ========================================================
    # 6. Valida o preco padronizado
    # ========================================================

    preco = avaliacao["preco_padronizado"]

    if (
        not isinstance(preco, Decimal)
        or not preco.is_finite()
        or preco <= 0
    ):

        motivos.append("preco_padronizado_invalido")

        return resultado

    unidade_base = avaliacao["unidade_base"]
    dimensao = avaliacao["dimensao"]

    if not unidade_base or not dimensao:

        motivos.append("unidade_comparacao_nao_identificada")

        return resultado

    # ========================================================
    # 7. Aprova a elegibilidade financeira
    # ========================================================

    resultado.update({
        "status": "elegivel",
        "elegivel_preco": True,
        "preco_padronizado": preco,
        "unidade_base": unidade_base,
        "dimensao": dimensao,
    })

    return resultado

# ============================================================
# CI-024.05.03 - Integracao da equivalencia com precos
# ============================================================

def avaliar_comparabilidade_precos(
    registro_a,
    registro_b,
    data_referencia,
    confirmacao=None
):

    resultado = {
        "status": "revisao",
        "elegivel_comparacao": False,
        "identidade": None,
        "avaliacao_preco_a": None,
        "avaliacao_preco_b": None,
        "intervalo_dias": None,
        "confianca_comparacao": None,
        "preco_a": None,
        "preco_b": None,
        "unidade_base": None,
        "dimensao": None,
        "motivos": [],
    }

    motivos = resultado["motivos"]

    # ========================================================
    # 1. Valida os registros
    # ========================================================

    if (
        not isinstance(registro_a, RegistroHistoricoPreco)
        or not isinstance(registro_b, RegistroHistoricoPreco)
    ):

        resultado["status"] = "invalido"
        motivos.append("registros_invalidos")

        return resultado

    # ========================================================
    # 2. Garante o isolamento entre usuarios
    # ========================================================

    if registro_a.usuario_id != registro_b.usuario_id:

        resultado["status"] = "invalido"
        motivos.append("usuarios_diferentes")

        return resultado

    if type(data_referencia) is not date:

        resultado["status"] = "invalido"
        motivos.append("data_referencia_invalida")

        return resultado

    # ========================================================
    # 3. Valida a identidade e equivalencia dos produtos
    # ========================================================

    identidade = avaliar_identidade_comparacao(
        registro_a,
        registro_b,
        confirmacao
    )

    resultado["identidade"] = identidade

    if not identidade["elegivel_identidade"]:

        resultado["status"] = identidade["status"]
        motivos.append("identidade_nao_aprovada")

        return resultado

    # ========================================================
    # 4. Valida a data da confirmacao de equivalencia
    # ========================================================

    if confirmacao.data_confirmacao.tzinfo is not None:

        resultado["status"] = "invalido"
        motivos.append("confirmacao_com_fuso_horario")

        return resultado

    if confirmacao.data_confirmacao.date() > data_referencia:

        resultado["status"] = "invalido"
        motivos.append("confirmacao_com_data_futura")

        return resultado

    # ========================================================
    # 5. Avalia individualmente os precos
    # ========================================================

    avaliacao_a = avaliar_preco_elegivel(
        registro_a,
        data_referencia
    )

    avaliacao_b = avaliar_preco_elegivel(
        registro_b,
        data_referencia
    )

    resultado["avaliacao_preco_a"] = avaliacao_a
    resultado["avaliacao_preco_b"] = avaliacao_b

    if not avaliacao_a["elegivel_preco"]:

        motivos.append("preco_a_nao_elegivel")

    if not avaliacao_b["elegivel_preco"]:

        motivos.append("preco_b_nao_elegivel")

    if motivos:

        return resultado

    # ========================================================
    # 6. Valida a dimensao dos precos
    # ========================================================

    if avaliacao_a["dimensao"] != avaliacao_b["dimensao"]:

        resultado["status"] = "incompativel"
        motivos.append("dimensoes_diferentes")

        return resultado

    # ========================================================
    # 7. Valida a unidade padronizada
    # ========================================================

    if (
        avaliacao_a["unidade_base"]
        != avaliacao_b["unidade_base"]
    ):

        resultado["status"] = "incompativel"
        motivos.append("unidades_base_diferentes")

        return resultado

    # ========================================================
    # 8. Valida o intervalo entre as compras
    # ========================================================

    intervalo = abs(
        (
            registro_a.data_emissao.date()
            - registro_b.data_emissao.date()
        ).days
    )

    resultado["intervalo_dias"] = intervalo

    if intervalo > LIMITE_INTERVALO_COMPARACAO_DIAS:

        motivos.append(
            "intervalo_entre_compras_excedido"
        )

        return resultado

       # ========================================================
    # 9. Aprova a comparabilidade dos precos
    # ========================================================

    resultado.update({
        "status": "comparavel",
        "elegivel_comparacao": True,
        "preco_a": avaliacao_a["preco_padronizado"],
        "preco_b": avaliacao_b["preco_padronizado"],
        "unidade_base": avaliacao_a["unidade_base"],
        "dimensao": avaliacao_a["dimensao"],
    })

    resultado["confianca_comparacao"] = (
        classificar_confianca_comparacao(resultado)
    )

    if not resultado["confianca_comparacao"][
        "apto_exibir_comparacao"
    ]:

        resultado["status"] = "revisao"
        resultado["elegivel_comparacao"] = False

        motivos.append(
            "confianca_comparacao_insuficiente"
        )

    return resultado

# ============================================================
# CI-024.05.04 - Ranking de precos por estabelecimento
# ============================================================

def gerar_ranking_precos(
    registros,
    data_referencia,
    confirmacoes=()
):

    resultado = {
        "status": "revisao",
        "ranking_disponivel": False,
        "total_registros": 0,
        "total_estabelecimentos": 0,
        "total_comparacoes": 0,
        "unidade_base": None,
        "dimensao": None,
        "ranking": [],
        "comparacoes": [],
        "motivos": [],
    }

    motivos = resultado["motivos"]

    # ========================================================
    # 1. Valida os parametros
    # ========================================================

    if (
        not isinstance(registros, (list, tuple))
        or not isinstance(confirmacoes, (list, tuple))
        or type(data_referencia) is not date
    ):

        resultado["status"] = "invalido"
        motivos.append("parametros_invalidos")

        return resultado

    resultado["total_registros"] = len(registros)

    if len(registros) < 2:

        motivos.append("amostra_insuficiente")

        return resultado

    if any(
        not isinstance(registro, RegistroHistoricoPreco)
        for registro in registros
    ):

        resultado["status"] = "invalido"
        motivos.append("registros_invalidos")

        return resultado

    # ========================================================
    # 2. Isolamento entre usuarios
    # ========================================================

    usuario_id = registros[0].usuario_id

    if any(
        registro.usuario_id != usuario_id
        for registro in registros
    ):

        resultado["status"] = "invalido"
        motivos.append("usuarios_diferentes")

        return resultado

    # ========================================================
    # 3. Valida os estabelecimentos e precos
    # ========================================================

    estabelecimentos = {}
    avaliacoes = {}

    for registro in registros:

        identificacao = identificar_registro_historico(
            registro
        )

        if not identificacao["identificado"]:

            motivos.append("registro_nao_identificado")

            return resultado

        cnpj = identificacao["cnpj_emitente"]

        # Impede que o mesmo estabelecimento participe
        # mais de uma vez do ranking.

        if cnpj in estabelecimentos:

            motivos.append(
                "multiplas_observacoes_mesmo_estabelecimento"
            )

            return resultado

        avaliacao = avaliar_preco_elegivel(
            registro,
            data_referencia
        )

        if not avaliacao["elegivel_preco"]:

            motivos.append("preco_nao_elegivel")

            return resultado

        estabelecimentos[cnpj] = registro
        avaliacoes[cnpj] = avaliacao

    resultado["total_estabelecimentos"] = len(
        estabelecimentos
    )

    # ========================================================
    # 4. Valida todas as combinacoes entre estabelecimentos
    # ========================================================

    for registro_a, registro_b in combinations(
        registros,
        2
    ):

        par_a = (
            registro_a.identificador_produto,
            registro_a.descricao,
        )

        par_b = (
            registro_b.identificador_produto,
            registro_b.descricao,
        )

        confirmacoes_compativeis = []

        for confirmacao in confirmacoes:

            if not isinstance(
                confirmacao,
                ConfirmacaoEquivalencia
            ):

                continue

            if confirmacao.usuario_id != usuario_id:

                continue

            confirmado_a = (
                confirmacao.identificador_a,
                confirmacao.descricao_a,
            )

            confirmado_b = (
                confirmacao.identificador_b,
                confirmacao.descricao_b,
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

                confirmacoes_compativeis.append(
                    confirmacao
                )

        if len(confirmacoes_compativeis) != 1:

            motivos.append(
                "confirmacao_ausente_ou_ambigua"
            )

            return resultado

        comparacao = avaliar_comparabilidade_precos(
            registro_a=registro_a,
            registro_b=registro_b,
            data_referencia=data_referencia,
            confirmacao=confirmacoes_compativeis[0]
        )

        resultado["comparacoes"].append({
            "item_id_a": registro_a.item_id,
            "item_id_b": registro_b.item_id,
            "avaliacao": comparacao,
        })

        resultado["total_comparacoes"] += 1

        if not comparacao["elegivel_comparacao"]:

            motivos.append(
                "estabelecimentos_nao_comparaveis"
            )

            return resultado

    # ========================================================
    # 5. Constroi o ranking
    # ========================================================

    ranking = []

    for cnpj, registro in estabelecimentos.items():

        avaliacao = avaliacoes[cnpj]

        ranking.append({
            "posicao": None,
            "cnpj_emitente": cnpj,
            "estabelecimento": registro.estabelecimento,
            "identificador_produto": (
                registro.identificador_produto
            ),
            "descricao": registro.descricao,
            "item_id": registro.item_id,
            "lancamento_id": registro.lancamento_id,
            "data_emissao": registro.data_emissao,
            "preco_padronizado": (
                avaliacao["preco_padronizado"]
            ),
            "unidade_base": avaliacao["unidade_base"],
            "dimensao": avaliacao["dimensao"],
            "idade_preco_dias": (
                avaliacao["idade_preco_dias"]
            ),
        })

    # ========================================================
    # 6. Ordena pelo menor preco
    # ========================================================

    ranking.sort(
        key=lambda item: (
            item["preco_padronizado"],
            item["cnpj_emitente"],
        )
    )

    # ========================================================
    # 7. Define as posicoes com tratamento de empates
    # ========================================================

    posicao = 0
    preco_anterior = None

    for item in ranking:

        preco_atual = item["preco_padronizado"]

        if preco_atual != preco_anterior:

            posicao += 1

        item["posicao"] = posicao

        preco_anterior = preco_atual

    # ========================================================
    # 8. Finaliza o ranking
    # ========================================================

    resultado.update({
        "status": "classificado",
        "ranking_disponivel": True,
        "unidade_base": ranking[0]["unidade_base"],
        "dimensao": ranking[0]["dimensao"],
        "ranking": ranking,
    })

    return resultado

# ============================================================
# CI-024.05.05 - Calculo de economia potencial
# ============================================================

def calcular_economia_potencial(
    registro_referencia,
    registro_alternativo,
    data_referencia,
    confirmacao=None
):

    resultado = {
        "status": "revisao",
        "economia_disponivel": False,
        "comparacao": None,
        "estabelecimento_referencia": None,
        "estabelecimento_alternativo": None,
        "quantidade_base": None,
        "unidade_base": None,
        "preco_referencia": None,
        "preco_alternativo": None,
        "valor_compra_referencia": None,
        "valor_compra_estimado": None,
        "diferenca_financeira": None,
        "economia_potencial": None,
        "economia_percentual": None,
        "custo_adicional": None,
        "possui_economia": False,
        "motivos": [],
    }

    motivos = resultado["motivos"]

    # ========================================================
    # 1. Valida a comparabilidade dos precos
    # ========================================================

    comparacao = avaliar_comparabilidade_precos(
        registro_a=registro_referencia,
        registro_b=registro_alternativo,
        data_referencia=data_referencia,
        confirmacao=confirmacao
    )

    resultado["comparacao"] = comparacao

    if not comparacao["elegivel_comparacao"]:

        motivos.append("comparacao_nao_elegivel")

        return resultado

    # ========================================================
    # 2. Identifica os precos padronizados
    # ========================================================

    preco_referencia = comparacao["preco_a"]

    preco_alternativo = comparacao["preco_b"]

    # ========================================================
    # 3. Recupera a quantidade da compra original
    # ========================================================

    avaliacao_referencia = (
        comparacao["avaliacao_preco_a"]
    )

    normalizacao = (
        avaliacao_referencia["avaliacao_preco"]
        ["normalizacao"]
    )

    quantidade_base = normalizacao.get(
        "quantidade_base"
    )

    if (
        not isinstance(quantidade_base, Decimal)
        or not quantidade_base.is_finite()
        or quantidade_base <= 0
    ):

        resultado["status"] = "invalido"

        motivos.append(
            "quantidade_referencia_invalida"
        )

        return resultado

    # ========================================================
    # 4. Calcula os valores financeiros
    # ========================================================

    try:

        with localcontext() as contexto:

            contexto.prec = 34

            centavo = Decimal("0.01")

            # Preserva o valor fiscal da compra original.
            valor_referencia = Decimal(
                str(registro_referencia.valor_total)
            )

            if (
                not valor_referencia.is_finite()
                or valor_referencia <= 0
            ):

                resultado["status"] = "invalido"

                motivos.append(
                    "valor_referencia_invalido"
                )

                return resultado

            # Estima o custo no outro estabelecimento
            # considerando a mesma quantidade comprada.

            valor_estimado = (
                quantidade_base * preco_alternativo
            ).quantize(
                centavo,
                rounding=ROUND_HALF_UP
            )

            # Diferenca positiva representa economia.
            # Diferenca negativa representa custo adicional.

            diferenca = (
                valor_referencia - valor_estimado
            ).quantize(
                centavo,
                rounding=ROUND_HALF_UP
            )

            economia = max(
                diferenca,
                Decimal("0.00")
            )

            custo_adicional = max(
                -diferenca,
                Decimal("0.00")
            )

            economia_percentual = (
                economia
                / valor_referencia
                * Decimal("100")
            ).quantize(
                centavo,
                rounding=ROUND_HALF_UP
            )

    except (
        DecimalException,
        ValueError,
        TypeError
    ):

        resultado["status"] = "invalido"

        motivos.append(
            "calculo_economia_invalido"
        )

        return resultado

    # ========================================================
    # 5. Classifica o resultado financeiro
    # ========================================================

    if diferenca > 0:

        status = "economia_identificada"

    elif diferenca < 0:

        status = "custo_adicional"

    else:

        status = "precos_equivalentes"

    # ========================================================
    # 6. Finaliza o resultado
    # ========================================================

    resultado.update({
        "status": status,
        "economia_disponivel": True,
        "estabelecimento_referencia": (
            registro_referencia.estabelecimento
        ),
        "estabelecimento_alternativo": (
            registro_alternativo.estabelecimento
        ),
        "quantidade_base": quantidade_base,
        "unidade_base": comparacao["unidade_base"],
        "preco_referencia": preco_referencia,
        "preco_alternativo": preco_alternativo,
        "valor_compra_referencia": valor_referencia,
        "valor_compra_estimado": valor_estimado,
        "diferenca_financeira": diferenca,
        "economia_potencial": economia,
        "economia_percentual": economia_percentual,
        "custo_adicional": custo_adicional,
        "possui_economia": economia > 0,
    })

    return resultado

# ============================================================
# CI-024.05.06 - Confiabilidade da comparacao de precos
# ============================================================

def classificar_confianca_comparacao(comparacao):

    resultado = {
        "status": "invalido",
        "nivel_confianca": "nenhuma",
        "apto_exibir_comparacao": False,
        "preco_atual_confirmado": False,
        "idade_preco_a": None,
        "idade_preco_b": None,
        "intervalo_dias": None,
        "motivos": [],
        "limitacoes": [
            "precos_historicos_observados",
            "disponibilidade_nao_verificada",
            "descontos_globais_nao_considerados",
        ],
    }

    motivos = resultado["motivos"]

    # ========================================================
    # 1. Valida a estrutura
    # ========================================================

    if not isinstance(comparacao, dict):

        motivos.append("comparacao_invalida")

        return resultado

    # ========================================================
    # 2. Verifica a elegibilidade da comparacao
    # ========================================================

    if comparacao.get("elegivel_comparacao") is not True:

        resultado["status"] = "revisao"

        motivos.append("comparacao_nao_elegivel")

        return resultado

    # ========================================================
    # 3. Recupera a identidade dos produtos
    # ========================================================

    identidade = comparacao.get("identidade")

    if (
        not isinstance(identidade, dict)
        or identidade.get("equivalencia_confirmada")
        is not True
        or identidade.get("elegivel_identidade")
        is not True
    ):

        motivos.append(
            "equivalencia_nao_confirmada"
        )

        return resultado

    # ========================================================
    # 4. Recupera as avaliacoes financeiras
    # ========================================================

    avaliacao_a = comparacao.get(
        "avaliacao_preco_a"
    )

    avaliacao_b = comparacao.get(
        "avaliacao_preco_b"
    )

    for avaliacao in (avaliacao_a, avaliacao_b):

        if (
            not isinstance(avaliacao, dict)
            or avaliacao.get("elegivel_preco")
            is not True
        ):

            motivos.append("preco_nao_elegivel")

            return resultado

        dados_financeiros = avaliacao.get(
            "avaliacao_preco"
        )

        if (
            not isinstance(dados_financeiros, dict)
            or dados_financeiros.get("nivel_confianca")
            != "alta"
            or dados_financeiros.get("elegivel_comparacao")
            is not True
        ):

            motivos.append(
                "confianca_financeira_insuficiente"
            )

            return resultado

    # ========================================================
    # 5. Recupera a atualidade dos precos
    # ========================================================

    idade_a = avaliacao_a.get(
        "idade_preco_dias"
    )

    idade_b = avaliacao_b.get(
        "idade_preco_dias"
    )

    intervalo = comparacao.get(
        "intervalo_dias"
    )

    if any(
        type(valor) is not int or valor < 0
        for valor in (
            idade_a,
            idade_b,
            intervalo,
        )
    ):

        motivos.append("dados_temporais_invalidos")

        return resultado

    if intervalo != abs(idade_a - idade_b):

        motivos.append("intervalo_temporal_inconsistente")

        return resultado

    resultado.update({
        "idade_preco_a": idade_a,
        "idade_preco_b": idade_b,
        "intervalo_dias": intervalo,
    })

    # ========================================================
    # 6. Aplica os limites gerais
    # ========================================================

    if max(idade_a, idade_b) > LIMITE_DIAS_PRECO_RECENTE:

        resultado["status"] = "revisao"

        motivos.append("precos_desatualizados")

        return resultado

    if intervalo > LIMITE_INTERVALO_COMPARACAO_DIAS:

        resultado["status"] = "revisao"

        motivos.append(
            "intervalo_comparacao_excedido"
        )

        return resultado

    # ========================================================
    # 7. Classifica a confiabilidade
    # ========================================================

    if (
        max(idade_a, idade_b)
        <= LIMITE_DIAS_CONFIANCA_ALTA

        and intervalo
        <= LIMITE_INTERVALO_CONFIANCA_ALTA
    ):

        nivel = "alta"

        motivos.append(
            "precos_recentes_e_temporalmente_proximos"
        )

    else:

        nivel = "media"

        if (
            max(idade_a, idade_b)
            > LIMITE_DIAS_CONFIANCA_ALTA
        ):

            resultado["limitacoes"].append(
                "preco_com_mais_de_sete_dias"
            )

        if (
            intervalo
            > LIMITE_INTERVALO_CONFIANCA_ALTA
        ):

            resultado["limitacoes"].append(
                "intervalo_superior_a_tres_dias"
            )

    # ========================================================
    # 8. Finaliza a classificacao
    # ========================================================

    resultado.update({
        "status": "classificado",
        "nivel_confianca": nivel,
        "apto_exibir_comparacao": True,
    })

    return resultado