# ============================================================
# COMPRAS INTELIGENTES
# CI-024.04.04 - Estatisticas do historico de precos
# ============================================================

from decimal import (
    Decimal,
    DecimalException,
    localcontext,
)

from historico_precos import identificar_registro_historico

from avaliador_precos import avaliar_preco_para_comparacao

from statistics import median


VERSAO_ESTATISTICAS_PRECOS = "1.0.0"


# ============================================================
# CI-024.04.04.01 - Preparacao e deduplicacao dos registros
# ============================================================

def preparar_registros_historicos(registros):

    resultado = {
        "total_recebidos": 0,
        "total_preparados": 0,
        "total_duplicados_identicos": 0,
        "total_registros_conflitantes": 0,
        "total_revisao": 0,
        "registros_preparados": [],
        "em_revisao": [],
    }

    candidatos = {}

    # ========================================================
    # 1. Agrupa registros pela identidade do item
    # ========================================================

    for registro in registros:

        resultado["total_recebidos"] += 1

        if (
            not isinstance(registro.usuario_id, str)
            or not registro.usuario_id.strip()
            or registro.usuario_id != registro.usuario_id.strip()
            or type(registro.item_id) is not int
            or registro.item_id <= 0
        ):

            resultado["em_revisao"].append({
                "registro": registro,
                "motivos": [
                    "identidade_registro_invalida"
                ],
            })

            continue

        chave = (
            registro.usuario_id,
            registro.item_id,
        )

        if chave not in candidatos:

            candidatos[chave] = []

        candidatos[chave].append(registro)

    # ========================================================
    # 2. Identifica duplicidades e conflitos
    # ========================================================

    for grupo in candidatos.values():

        registro = grupo[0]

        if len(grupo) > 1:

            registros_identicos = all(
                item == registro
                for item in grupo
            )

            if registros_identicos:

                resultado[
                    "total_duplicados_identicos"
                ] += len(grupo) - 1

            else:

                # Nao escolhe arbitrariamente um registro
                # quando o mesmo ID apresenta dados diferentes.

                resultado[
                    "total_registros_conflitantes"
                ] += len(grupo)

                for item in grupo:

                    resultado["em_revisao"].append({
                        "registro": item,
                        "motivos": [
                            "registro_duplicado_conflitante"
                        ],
                    })

                continue

        # ====================================================
        # 3. Valida a identificacao do registro
        # ====================================================

        identificacao = identificar_registro_historico(
            registro
        )

        if not identificacao["identificado"]:

            resultado["em_revisao"].append({
                "registro": registro,
                "motivos": identificacao["motivos"],
            })

            continue

        # ====================================================
        # 4. Valida a compatibilidade temporal
        #
        # O MySQL atualmente fornece datas sem fuso horario.
        # Nao mistura datas com fusos diferentes nesta etapa.
        # ====================================================

        if registro.data_emissao.tzinfo is not None:

            resultado["em_revisao"].append({
                "registro": registro,
                "motivos": [
                    "data_com_fuso_nao_padronizado"
                ],
            })

            continue

        # ====================================================
        # 5. Adiciona o registro preparado
        # ====================================================

        resultado["registros_preparados"].append(
            registro
        )

    # ========================================================
    # 6. Consolida os indicadores
    # ========================================================

    resultado["total_preparados"] = len(
        resultado["registros_preparados"]
    )

    resultado["total_revisao"] = len(
        resultado["em_revisao"]
    )

    return resultado

# ============================================================
# CI-024.04.04.02 - Classificacao das series de precos
# ============================================================

def classificar_serie_preco(registro, avaliacao):

    normalizacao = avaliacao["normalizacao"]

    confianca = avaliacao["confianca"]

    motivos = set(avaliacao["motivos"])

    # ========================================================
    # 1. Exige normalizacao identificada
    # ========================================================

    if not normalizacao["identificado"]:

        return None

    if avaliacao["preco_padronizado"] is None:

        return None

    if avaliacao["preco_padronizado"] <= 0:

        return None

    # ========================================================
    # 2. Exige consistencia financeira
    # ========================================================

    if confianca["consistencia_financeira"] is not True:

        return None

    # ========================================================
    # 3. Serie de precos validados
    # ========================================================

    if (
        avaliacao["status"] == "validado"
        and avaliacao["elegivel_comparacao"] is True
        and avaliacao["nivel_confianca"] == "alta"
        and avaliacao["origem_valor"] == "fiscal_extraido"
        and not motivos
    ):

        return "validado"

    # ========================================================
    # 4. Serie de precos estimados
    # ========================================================

    if (
        avaliacao["status"] == "revisao"
        and avaliacao["origem_valor"] == "calculado"
        and avaliacao["nivel_confianca"] == "media"
        and motivos == {"valor_calculado"}
    ):

        return "estimado"

    # ========================================================
    # 5. Serie sem origem verificada
    # ========================================================

    if (
        avaliacao["status"] == "revisao"
        and avaliacao["nivel_confianca"] == "indeterminada"
        and registro.valor_total is not None
        and registro.origem_valor in (
            None,
            "total_informado_origem_nao_verificada"
        )
        and registro.metodo_extracao is None
        and motivos == {"origem_nao_verificada"}
    ):

        return "origem_nao_verificada"

    # ========================================================
    # 6. Demais casos permanecem em revisao
    # ========================================================

    return None

# ============================================================
# CI-024.04.04.02 - Formacao das series historicas
# ============================================================

def construir_series_historicas(registros):

    preparacao = preparar_registros_historicos(
        registros
    )

    resultado = {
        "preparacao": preparacao,
        "total_recebidos": preparacao["total_recebidos"],
        "total_preparados": preparacao["total_preparados"],
        "total_observacoes": 0,
        "total_series": 0,
        "total_validado": 0,
        "total_estimado": 0,
        "total_origem_nao_verificada": 0,
        "total_revisao": 0,
        "series": {},
        "em_revisao": list(
            preparacao["em_revisao"]
        ),
    }

    for registro in preparacao["registros_preparados"]:

        # ====================================================
        # 1. Recupera a identificacao do historico
        # ====================================================

        identificacao = identificar_registro_historico(
            registro
        )

        # ====================================================
        # 2. Avalia o preco
        # ====================================================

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
            )
        )

        # ====================================================
        # 3. Define a serie de precos
        # ====================================================

        tipo_serie = classificar_serie_preco(
            registro,
            avaliacao
        )

        if tipo_serie is None:

            resultado["em_revisao"].append({
                "registro": registro,
                "motivos": (
                    avaliacao["motivos"]
                    or ["preco_nao_elegivel_para_serie"]
                ),
                "avaliacao": avaliacao,
            })

            continue

        # ====================================================
        # 4. Cria a chave da serie historica
        #
        # Separa:
        # - Usuario
        # - Estabelecimento
        # - Produto
        # - Dimensao
        # - Unidade base
        # - Tipo de serie
        # ====================================================

        chave = (
            *identificacao["chave_historico"],
            avaliacao["dimensao"],
            avaliacao["unidade_base"],
            tipo_serie,
        )

        if chave not in resultado["series"]:

            resultado["series"][chave] = []

        # ====================================================
        # 5. Adiciona a observacao de preco
        # ====================================================

        observacao = {
            "registro": registro,
            "tipo_serie": tipo_serie,

            "preco_padronizado": (
                avaliacao["preco_padronizado"]
            ),

            "quantidade_base": (
                avaliacao["quantidade_base"]
            ),

            "unidade_base": (
                avaliacao["unidade_base"]
            ),

            "dimensao": (
                avaliacao["dimensao"]
            ),

            "valor_total_utilizado": (
                avaliacao["normalizacao"][
                    "valor_total_utilizado"
                ]
            ),

            "avaliacao": avaliacao,
        }

        resultado["series"][chave].append(
            observacao
        )

        resultado["total_observacoes"] += 1

        resultado[f"total_{tipo_serie}"] += 1

    # ========================================================
    # 6. Ordena as observacoes cronologicamente
    # ========================================================

    for serie in resultado["series"].values():

        serie.sort(
            key=lambda observacao: (
                observacao["registro"].data_emissao,
                observacao["registro"].lancamento_id,
                observacao["registro"].item_id,
            )
        )

    # ========================================================
    # 7. Consolida os indicadores
    # ========================================================

    resultado["total_series"] = len(
        resultado["series"]
    )

    resultado["total_revisao"] = len(
        resultado["em_revisao"]
    )

    return resultado

# ============================================================
# CI-024.04.04.03 - Consolidacao por compra distinta
# ============================================================

def consolidar_compras_por_serie(registros):

    historico = construir_series_historicas(
        registros
    )

    resultado = {
        "historico": historico,
        "total_compras_distintas": 0,
        "total_compras_por_serie": 0,
        "total_observacoes_consolidadas": 0,
        "total_series": 0,
        "total_revisao": 0,
        "series": {},
        "em_revisao": list(
            historico["em_revisao"]
        ),
    }

    compras_distintas = set()

    # ========================================================
    # 1. Verifica consistencia dos lancamentos
    #
    # Uma mesma compra do usuario nao deve possuir
    # datas ou estabelecimentos conflitantes.
    # ========================================================

    dados_lancamentos = {}

    for chave, observacoes in historico["series"].items():

        cnpj = chave[1]

        for observacao in observacoes:

            registro = observacao["registro"]

            chave_compra = (
                registro.usuario_id,
                registro.lancamento_id,
            )

            if chave_compra not in dados_lancamentos:

                dados_lancamentos[chave_compra] = set()

            dados_lancamentos[chave_compra].add((
                registro.data_emissao,
                cnpj,
            ))

    compras_conflitantes = {
        chave
        for chave, dados in dados_lancamentos.items()
        if len(dados) > 1
    }

    # ========================================================
    # 2. Percorre as series separadamente
    # ========================================================

    for chave, observacoes in historico["series"].items():

        grupos_compra = {}

        # ====================================================
        # 3. Agrupa observacoes pelo lancamento
        # ====================================================

        for observacao in observacoes:

            registro = observacao["registro"]

            chave_compra = (
                registro.usuario_id,
                registro.lancamento_id,
            )

            if chave_compra in compras_conflitantes:

                resultado["em_revisao"].append({
                    "registro": registro,
                    "motivos": [
                        "dados_lancamento_conflitantes"
                    ],
                })

                continue

            if chave_compra not in grupos_compra:

                grupos_compra[chave_compra] = []

            grupos_compra[chave_compra].append(
                observacao
            )

        compras_consolidadas = []

        # ====================================================
        # 4. Calcula o preco medio de cada compra
        # ====================================================

        for chave_compra, itens in grupos_compra.items():

            try:

                with localcontext() as contexto:

                    contexto.prec = 34

                    quantidades = [
                        item["quantidade_base"]
                        for item in itens
                    ]

                    valores = [
                        item["valor_total_utilizado"]
                        for item in itens
                    ]

                    if any(
                        not isinstance(valor, Decimal)
                        or not valor.is_finite()
                        or valor <= 0
                        for valor in quantidades + valores
                    ):

                        raise ValueError(
                            "Quantidade ou valor invalido."
                        )

                    quantidade_total = sum(
                        quantidades,
                        Decimal("0")
                    )

                    valor_total = sum(
                        valores,
                        Decimal("0")
                    )

                    preco_medio = (
                        valor_total / quantidade_total
                    )

                    if (
                        not preco_medio.is_finite()
                        or preco_medio <= 0
                    ):

                        raise ValueError(
                            "Preco medio invalido."
                        )

            except (
                DecimalException,
                ValueError,
                TypeError,
                ZeroDivisionError
            ):

                for item in itens:

                    resultado["em_revisao"].append({
                        "registro": item["registro"],
                        "motivos": [
                            "consolidacao_financeira_invalida"
                        ],
                    })

                continue

            # ================================================
            # 5. Cria a observacao consolidada da compra
            # ================================================

            primeiro = itens[0]

            registro = primeiro["registro"]

            compra = {
                "usuario_id": registro.usuario_id,
                "lancamento_id": registro.lancamento_id,
                "data_emissao": registro.data_emissao,
                "tipo_serie": primeiro["tipo_serie"],
                "dimensao": primeiro["dimensao"],
                "unidade_base": primeiro["unidade_base"],

                "total_itens": len(itens),

                "item_ids": [
                    item["registro"].item_id
                    for item in itens
                ],

                "quantidade_base": quantidade_total,
                "valor_total_utilizado": valor_total,
                "preco_medio_compra": preco_medio,
            }

            compras_consolidadas.append(compra)

            compras_distintas.add(chave_compra)

            resultado[
                "total_observacoes_consolidadas"
            ] += len(itens)

            resultado[
                "total_compras_por_serie"
            ] += 1

        # ====================================================
        # 6. Ordena as compras
        # ====================================================

        compras_consolidadas.sort(
            key=lambda compra: (
                compra["data_emissao"],
                compra["lancamento_id"],
            )
        )

        if compras_consolidadas:

            resultado["series"][chave] = (
                compras_consolidadas
            )

    # ========================================================
    # 7. Consolida os indicadores gerais
    # ========================================================

    resultado["total_compras_distintas"] = len(
        compras_distintas
    )

    resultado["total_series"] = len(
        resultado["series"]
    )

    resultado["total_revisao"] = len(
        resultado["em_revisao"]
    )

    return resultado

# ============================================================
# CI-024.04.04.04 - Calculo dos indicadores estatisticos
# ============================================================

def calcular_indicadores_serie(compras):

    if not compras:

        return None

    # ========================================================
    # 1. Ordena as compras cronologicamente
    # ========================================================

    compras_ordenadas = sorted(
        compras,
        key=lambda compra: (
            compra["data_emissao"],
            compra["lancamento_id"],
        )
    )

    primeira = compras_ordenadas[0]

    ultima = compras_ordenadas[-1]

    # ========================================================
    # 2. Preserva a compatibilidade da serie
    # ========================================================

    grupos = {
        (
            compra["usuario_id"],
            compra["tipo_serie"],
            compra["dimensao"],
            compra["unidade_base"],
        )
        for compra in compras_ordenadas
    }

    if len(grupos) != 1:

        raise ValueError(
            "Compras pertencem a series incompativeis."
        )

    # ========================================================
    # 3. Identifica os precos das compras
    # ========================================================

    precos = [
        compra["preco_medio_compra"]
        for compra in compras_ordenadas
    ]

    # ========================================================
    # 4. Identifica as datas distintas
    # ========================================================

    datas = {
        compra["data_emissao"].date()
        for compra in compras_ordenadas
    }

    primeira_data = min(datas)

    ultima_data = max(datas)

    compras_primeira_data = [
        compra
        for compra in compras_ordenadas
        if compra["data_emissao"].date() == primeira_data
    ]

    compras_ultima_data = [
        compra
        for compra in compras_ordenadas
        if compra["data_emissao"].date() == ultima_data
    ]

    # ========================================================
    # 5. Calcula os indicadores com precisao decimal
    # ========================================================

    with localcontext() as contexto:

        contexto.prec = 34

        quantidade_total = sum(
            (
                compra["quantidade_base"]
                for compra in compras_ordenadas
            ),
            Decimal("0")
        )

        valor_total = sum(
            (
                compra["valor_total_utilizado"]
                for compra in compras_ordenadas
            ),
            Decimal("0")
        )

        if (
            not quantidade_total.is_finite()
            or quantidade_total <= 0
            or not valor_total.is_finite()
            or valor_total <= 0
        ):

            raise ValueError(
                "Totais invalidos para os indicadores."
            )

        menor_preco = min(precos)

        maior_preco = max(precos)

        preco_medio_ponderado = (
            valor_total / quantidade_total
        )

        preco_mediano = median(precos)

        # ====================================================
        # 6. Calcula a media ponderada por data
        # ====================================================

        def preco_medio_data(compras_data):

            quantidade = sum(
                (
                    compra["quantidade_base"]
                    for compra in compras_data
                ),
                Decimal("0")
            )

            valor = sum(
                (
                    compra["valor_total_utilizado"]
                    for compra in compras_data
                ),
                Decimal("0")
            )

            if quantidade <= 0:

                return None

            return valor / quantidade

        preco_primeira_data = preco_medio_data(
            compras_primeira_data
        )

        preco_ultima_data = preco_medio_data(
            compras_ultima_data
        )

        # ====================================================
        # 7. Calcula a variacao percentual
        #
        # Exige pelo menos duas datas distintas.
        # ====================================================

        variacao_percentual = None

        if (
            len(datas) >= 2
            and preco_primeira_data is not None
            and preco_primeira_data > 0
            and preco_ultima_data is not None
        ):

            variacao_percentual = (
                (
                    preco_ultima_data
                    - preco_primeira_data
                )
                / preco_primeira_data
                * Decimal("100")
            )

        # ====================================================
        # 8. Identifica o ultimo preco sem ambiguidade
        #
        # O ID do lancamento nao comprova a ordem real
        # das compras realizadas na mesma data e horario.
        # ====================================================

        compras_mais_recentes = [
            compra
            for compra in compras_ordenadas
            if compra["data_emissao"] == ultima["data_emissao"]
        ]

        precos_mais_recentes = {
            compra["preco_medio_compra"]
            for compra in compras_mais_recentes
        }

        ultimo_preco = None

        ultimo_preco_ambiguo = (
            len(precos_mais_recentes) > 1
        )

        if len(precos_mais_recentes) == 1:

            ultimo_preco = next(
                iter(precos_mais_recentes)
            )

    # ========================================================
    # 9. Consolida o resultado
    # ========================================================

    return {
        "tipo_serie": primeira["tipo_serie"],
        "dimensao": primeira["dimensao"],
        "unidade_base": primeira["unidade_base"],

        "total_compras": len(compras_ordenadas),

        "total_datas_distintas": len(datas),

        "total_itens": sum(
            compra["total_itens"]
            for compra in compras_ordenadas
        ),

        "quantidade_total": quantidade_total,

        "valor_total_utilizado": valor_total,

        "menor_preco": menor_preco,

        "maior_preco": maior_preco,

        "preco_medio_ponderado": preco_medio_ponderado,

        "preco_mediano": preco_mediano,

        "ultimo_preco": ultimo_preco,

        "ultimo_preco_ambiguo": ultimo_preco_ambiguo,

        "primeira_compra": primeira["data_emissao"],

        "ultima_compra": ultima["data_emissao"],

        "preco_medio_primeira_data": preco_primeira_data,

        "preco_medio_ultima_data": preco_ultima_data,

        "variacao_percentual": variacao_percentual,

        "possui_evolucao_temporal": len(datas) >= 2,

        "compras": compras_ordenadas,
    }

# ============================================================
# CI-024.04.04.04 - Indicadores de todas as series historicas
# ============================================================

def calcular_indicadores_historicos(registros):

    consolidacao = consolidar_compras_por_serie(
        registros
    )

    resultado = {
        "versao": VERSAO_ESTATISTICAS_PRECOS,

        "consolidacao": consolidacao,

        "total_compras_distintas": (
            consolidacao["total_compras_distintas"]
        ),

        "total_series": consolidacao["total_series"],

        "total_series_com_indicadores": 0,

        "total_series_sem_indicadores": 0,

        "indicadores": {},

        "series_invalidas": [],
    }

    # ========================================================
    # Calcula os indicadores de cada serie isoladamente
    # ========================================================

    for chave, compras in consolidacao["series"].items():

        try:

            indicadores = calcular_indicadores_serie(
                compras
            )

            if indicadores is None:

                raise ValueError(
                    "Serie sem compras consolidadas."
                )

        except (
            DecimalException,
            ValueError,
            TypeError,
            ZeroDivisionError
        ):

            resultado["series_invalidas"].append({
                "chave": chave,
                "motivo": (
                    "calculo_indicadores_invalido"
                ),
            })

            continue

        # ====================================================
        # Adiciona a identificacao da serie historica
        # ====================================================

        indicadores.update({
            "usuario_id": chave[0],
            "cnpj_emitente": chave[1],
            "identificador_produto": chave[2],
        })

        resultado["indicadores"][chave] = (
            indicadores
        )

    # ========================================================
    # Consolida os totais
    # ========================================================

    resultado["total_series_com_indicadores"] = len(
        resultado["indicadores"]
    )

    resultado["total_series_sem_indicadores"] = len(
        resultado["series_invalidas"]
    )

    return resultado