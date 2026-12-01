from fastapi import FastAPI, UploadFile, File, HTTPException
import pdfplumber

# CI-022 - Tratamento de arquivos PDF inválidos e protegidos
from pdfminer.pdfparser import PDFSyntaxError
from pdfminer.pdfdocument import (
    PDFPasswordIncorrect,
    PDFTextExtractionNotAllowed
)
import re
import json
from datetime import datetime
from zoneinfo import ZoneInfo  # 🎯 Fuso horário de Brasília corrigido
from thefuzz import fuzz, process

app = FastAPI(title="Motor de Extração de Notas Fiscais - Local")

# 🎯 DEFINIÇÃO DO FUSO HORÁRIO LOCAL
FUSO_BR = ZoneInfo("America/Sao_Paulo")

# 🎯 DICIONÁRIO CENTRALIZADO NO PYTHON
MAPA_CATEGORIAS = {
    "Mercearia": ["FEIJAO", "FEIJÃO", "ARROZ", "OLEO", "ÓLEO", "SOYA", "AZEITE", "ACUCAR", "AÇÚCAR", "CAFE", "CAFÉ", "3CORACOES", "CAPS", "3C", "CAPPUCCINO", "CHA", "CHÁ", "LEAO", "ATUM", "MOLHO", "KISABOR", "EKMA", "KICALDO", "CAMIL", "SAL", "MACARRÃO", "MAC.", "D.BENTA", "RAV", "MEZZ", "4QJOS", "MIX SA", "GRANO", "AZEITOVA"],
    "Laticínios e Frios": ["LEITE", "NINHO", "MUSSARELA", "MUSS.", "QUEIJO", "QJOS", "QJO", "DANONE", "IOG", "IOGURTE", "RICOTA", "APRESUNTADO", "AURORA", "BATAV", "FERM", "ELEGE", "P QJ", "DUDUXO", "MASSA LEVE", "REQUEIJAO", "MANTEIGA", "PRESUNTO", "MORTADELA", "SALAME", "PEITO PERU"],
    "Snacks e Doces": ["BISCOITO", "BISC.", "CLUB SOCIAL", "BOMBOM", "LACTA", "SALG.", "ELMA", "CHIPS", "AMEND", "DOCE", "CRACKER", "RANCHEIRO", "VIVALE", "CHOCOLATE", "CHOC", "GAROTO", "NESTLE", "PASSATEMPO", "WAFER", "BAUDUCCO", "BALA", "FINI", "PIPOCA", "DORITOS", "RUFFLES", "CHEETOS", "PACOCA"],
    "Limpeza": ["OMO", "VANISH", "DETERG", "DET.PO", "AMAC ROUPA", "AMACITEL", "DESINF", "SANOL", "SAC ASSA", "SAC INST.BIO", "60X70", "ESPONJA", "SCOTCH", "BRITE", "PAPEL", "TOALHA", "BULNEZ", "GLADE", "LIMP.PERFUMADO"],
    "Higiene e Saúde": ["SAB.", "DOVE", "REXONA", "DESOD.", "DES.", "COLGATE", "CREME DENT", "CR.D.", "SHAMP", "KARITE", "AERO", "T.MINT"],
    "Suplementos": ["WHEY", "CREATINA", "BWELL", "MAG", "500MG", "PROTEIN", "GROWTH", "VITAMINA"],
    "Farmácia": ["NASOAR", "ENVELO", "FRASC", "REMEDIO", "REMEDIOS", "REM.", "MEDICAMENTO", "COMPRIMIDO", "COMP", "CAPSULA", "DIPIRONA", "PARACETAMOL", "IBUPROFENO", "NEOSALADINA", "DORFLEX", "NEOSALDINA", "POMADA", "FARMACIA", "DROGARIA", "BAND-AID", "GAZE", "ALCOOL 70"],
    "Hortifruti": ["MAND", "SUGUIM", "PEPINO", "ABOBORA", "ABÓBORA", "ITALIANA", "BATATA", "LAVADA", "ALHO", "CEBOLA", "TOMATE", "BANANA", "MACA", "MAÇÃ", "ALFACE", "CENOURA","MIX SA RUS GRANO 1kg"],
    "Padaria": ["PAO", "PÃO", "PULLMAN", "BISNAGUITO", "KIM"],
    "Bebidas": ["REF.", "SPRITE", "COCO", "PURO COCO", "AGUA", "ÁGUA", "CRYSTAL", "SUCO", "CERVEJA", "VINHO"],
    "Pet Shop": ["RACAO", "RAÇÃO", "PEDIGREE", "DOG", "CAT"],
    "Automóvel": ["GASOLINA", "ALCOOL", "DIESEL", "SHELL", "IPIRANGA", "COMBUSTIVEL", "POSTO", "MECANICO", "OLEO MOTOR"],
    "Estacionamento": ["ESTACIONAMENTO", "ZONA AZUL", "VALETE", "PARKING", "STOP BANK"],
    "Lazer": ["IFOOD", "BURGER", "MC DONALDS", "PIZZA", "CINEMA", "SHOW", "BAR", "RESTAURANTE", "OUTBACK"],
    "Educação": ["FACULDADE", "FAAP", "CURSO", "UDEMY", "LIVRO", "MATRICULA"],
    "Roupas": ["ROUPA", "CAMISA", "TENIS", "TÊNIS", "SAPATO", "CALCA", "CALÇA", "CASACO", "RENNER", "ZARA", "NIKE", "ADIDAS"]
}

# CI-022 - Normalização segura de valores numéricos
def normalizar_valor(valor_str):
    if valor_str is None:
        return 0.0

    valor_limpo = str(valor_str).strip()
    valor_limpo = valor_limpo.replace("R$", "").strip()

    if not valor_limpo:
        return 0.0

    # Formato brasileiro: 1.250,90
    if "," in valor_limpo:
        valor_limpo = valor_limpo.replace(".", "")
        valor_limpo = valor_limpo.replace(",", ".")

    # Valida o formato numérico
    if not re.fullmatch(r"\d+(?:\.\d+)?", valor_limpo):
        return 0.0

    try:
        return float(valor_limpo)
    except (ValueError, OverflowError):
        return 0.0


# ============================================================
# CI-022 - IDENTIFICAÇÃO DO DOCUMENTO FISCAL
# ============================================================

def identificar_documento_fiscal(texto):
    if not texto or not texto.strip():
        return False

    texto = texto.upper()

    indicadores_fiscais = [
        r"\bNFC[-\s]?E\b",
        r"\bNF[-\s]?E\b",
        r"\bDANFE\b",
        r"\bCUPOM\s+FISCAL\b",
        r"NOTA\s+FISCAL\s+ELETR[ÔO]NICA",
        r"DOCUMENTO\s+AUXILIAR\s+DA\s+NOTA\s+FISCAL"
    ]

    possui_indicador = any(
        re.search(padrao, texto)
        for padrao in indicadores_fiscais
    )

    possui_cnpj = bool(
        re.search(
            r"\bCNPJ\s*:?\s*"
            r"\d{2}\.?\d{3}\.?\d{3}/?\d{4}-?\d{2}\b",
            texto
        )
    )

    return possui_indicador and possui_cnpj

def classificar_produto_local(nome_produto):
    nome_alvo = nome_produto.upper()
    melhor_categoria = "Outros"
    maior_score = 0

    for categoria, palavras_chave in MAPA_CATEGORIAS.items():
        for keyword in palavras_chave:
            if keyword in nome_alvo:
                return categoria

            score = fuzz.partial_ratio(keyword, nome_alvo)
            if score > maior_score and score > 80:
                maior_score = score
                melhor_categoria = categoria

    return melhor_categoria

def extrair_nome_emitente(linhas):
    """Localiza o emitente acima do CNPJ, sem confundir com dados do consumidor."""
    for indice, linha in enumerate(linhas):
        if re.search(r"\bCNPJ\s*:?\s*\d{2}\.?\d{3}\.?\d{3}", linha, re.IGNORECASE):
            for anterior in reversed(linhas[max(0, indice - 3):indice]):
                candidato = anterior.strip()
                if (3 <= len(candidato) <= 120
                        and not re.search(r"consulta|secretaria|fazenda|governo|data/hora|https?://", candidato, re.IGNORECASE)
                        and re.search(r"[A-Za-zÀ-ÿ]", candidato)):
                    return candidato
    return None



def extrair_valores_financeiros(texto):
    """Extrai subtotal, desconto e valor pago da nota fiscal."""

    def localizar(padrao):
        match = re.search(padrao, texto, re.IGNORECASE)
        if not match:
            return None

        valor = match.group(1).strip()
        valor = valor.replace(".", "").replace(",", ".")

        try:
            return round(float(valor), 2)
        except ValueError:
            return None

    moeda = r"(\d{1,3}(?:\.\d{3})*,\d{2}|\d+,\d{2})"

    subtotal = localizar(
        rf"Valor\s+total\s*(?:R\$)?\s*:?\s*{moeda}"
    )

    desconto = localizar(
        rf"Descontos?\s*(?:R\$)?\s*:?\s*{moeda}"
    )

    valor_pago = localizar(
        rf"Valor\s+a\s+pagar\s*(?:R\$)?\s*:?\s*{moeda}"
    )

    if valor_pago is None:
        valor_pago = localizar(
            rf"Valor\s+pago\s*(?:R\$)?\s*:?\s*{moeda}"
        )

    return {
        "subtotal": subtotal,
        "desconto": desconto,
        "valorPago": valor_pago
    }


@app.post("/extrair-nota")
async def extrair_nota(file: UploadFile = File(...)):
    print(f"\n[PYTHON] ==== NOVA REQUISIÇÃO (CATEGORIZAÇÃO LOCAL): {file.filename} ====")

    if not file.filename.lower().endswith('.pdf'):
        raise HTTPException(status_code=400, detail="O arquivo enviado precisa ser um PDF.")

    itens_extraidos = []
    estabelecimento = None
    data_emissao_final = None

    try:
        with pdfplumber.open(file.file) as pdf:
            texto_completo = ""
            for pagina in pdf.pages:
                texto_completo += pagina.extract_text() or ""

            linhas = texto_completo.split('\n')
            print(f"[PYTHON] Total de linhas brutas identificadas: {len(linhas)}")

            # ============================================================
            # CI-022 - VALIDAÇÃO DO TIPO DE DOCUMENTO FISCAL
            # ============================================================

            if not identificar_documento_fiscal(texto_completo):
                print("[CI-022] Documento fiscal não identificado.")

                raise HTTPException(
                    status_code=422,
                    detail=(
                        "O documento enviado não foi reconhecido "
                        "como uma nota ou cupom fiscal válido."
                    )
                )

            print("[CI-022] Identificação fiscal inicial aprovada.")

            # Prioriza a data explicitamente identificada como EMISSÃO,
            # e não a data em que o usuário consultou/imprimiu o PDF.
           # ============================================================
            # CI-022 - VALIDAÇÃO DA DATA DE EMISSÃO
            # ============================================================

            match_data = re.search(
                r"Emiss[aã]o\s*:?\s*(\d{2}/\d{2}/\d{4})",
                texto_completo,
                re.IGNORECASE
            )

            if not match_data:
                raise HTTPException(
                    status_code=422,
                    detail="Não foi possível identificar a data de emissão."
                )

            try:
                data_emissao = datetime.strptime(
                    match_data.group(1),
                    "%d/%m/%Y"
                ).date()

            except ValueError:
                raise HTTPException(
                    status_code=422,
                    detail="A data de emissão da nota fiscal é inválida."
                )

            # Impede notas com data de emissão futura
            if data_emissao > datetime.now(FUSO_BR).date():
                raise HTTPException(
                    status_code=422,
                    detail="A nota fiscal possui uma data de emissão futura."
                )

            data_emissao_final = data_emissao.isoformat()

            print(f"[CI-022] Data de emissão validada: {data_emissao_final}")

            # Prioriza o nome real do emitente, que normalmente está acima do CNPJ.
            nome_emitente = extrair_nome_emitente(linhas)
            if nome_emitente:
                estabelecimento = nome_emitente
            else:
                # Compatibilidade com notas antigas sem cabeçalho estruturado.
                texto_caps = texto_completo.upper()
                if any(x in texto_caps for x in ("WMS SUPERMERCADOS", "SONDA", "WALMART")):
                    estabelecimento = "WMS SUPERMERCADOS (SONDA/WALMART)"
                elif any(x in texto_caps for x in ("SENDAS", "ASSAI", "ASSAÍ")):
                    estabelecimento = "SENDAS DISTRIBUIDORA (ASSAI)"
                elif any(x in texto_caps for x in ("RAIADROGASIL", "DROGASIL")):
                    estabelecimento = "RAIADROGASIL S.A."
                elif "ATACADAO" in texto_caps or "ATACADÃO" in texto_caps:
                    estabelecimento = "ATACADAO S.A."
                    # ============================================================
                # CI-022 - VALIDAÇÃO DO ESTABELECIMENTO
                # ============================================================

                estabelecimentos_invalidos = {
                    "NOTA FISCAL",
                    "NOTA FISCAL ELETRÔNICA",
                    "DOCUMENTO AUXILIAR",
                    "DANFE",
                    "NFC-E",
                    "NF-E",
                    "DESCONHECIDO",
                    "LANÇAMENTO IMPORTADO"
                }

                if (
                    not estabelecimento
                    or estabelecimento.strip().upper() in estabelecimentos_invalidos
                    or len(estabelecimento.strip()) < 3
                ):
                    raise HTTPException(
                        status_code=422,
                        detail="Não foi possível identificar o estabelecimento da nota fiscal."
                    )

                estabelecimento = estabelecimento.strip()
            print(f"[PYTHON] Estabelecimento identificado: {estabelecimento}")

            nome_pendente = None
            for linha in linhas:
                linha_str = linha.strip()

                if re.search(r'\(C[oó]digo:', linha_str, re.IGNORECASE):

                # CI-022 - Impede a perda de produtos durante a extração
                    if nome_pendente is not None:
                        raise HTTPException(
                            status_code=422,
                            detail=(
                                "Não foi possível concluir a extração "
                                "de todos os produtos da nota fiscal."
                            )
                        )
                    idx_codigo = re.search(r'\(C[oó]digo:', linha_str, re.IGNORECASE)
                    nome = linha_str[:idx_codigo.start()]

                    # Preserva números e dimensões dos produtos
                    nome = nome.strip()

                    # Remove apenas espaços duplicados
                    nome = re.sub(r'\s+', ' ', nome)

                    if len(nome) > 2:
                        nome_pendente = nome
                    continue

                if nome_pendente:
                    match_preco = re.search(r'Unit?\.?:?\s*([\d\.,]+)', linha_str, re.IGNORECASE)
                    match_qtd = re.search(r'Qtde?\.?:?\s*([\d\.,]+)', linha_str, re.IGNORECASE)


                    # CI-022 - Extração da unidade de medida
                    match_unidade = re.search(
                        r'\bUN\s*:\s*([A-Z0-9Ç]+)\b',
                        linha_str,
                        re.IGNORECASE
                    )

                    unidade_original = (
                        match_unidade.group(1).upper()
                        if match_unidade else None
                    )
                    mapa_unidades = {
                        "UN": "un",
                        "UN9": "un",
                        "UND": "un",
                        "UND9": "un",
                        "UNID": "un",
                        "KG": "kg",
                        "KG9": "kg",
                        "G": "g",
                        "GR": "g",
                        "L": "lt",
                        "LT": "lt",
                        "ML": "ml",
                        "PC": "pc",
                        "PÇ": "pc",
                        "CX": "cx",
                        "CXA1": "cx",
                        "PCT": "pct",
                        "PCT9": "pct",
                        "LTA9": "un",
                        "FRC9": "un",
                        "DZ": "dz"
                    }

                    unidade = mapa_unidades.get(unidade_original)


                    if match_preco:
                        preco = normalizar_valor(match_preco.group(1))

                        # CI-022 - Validação da quantidade
                        if not match_qtd:
                            raise HTTPException(
                                status_code=422,
                                detail="Não foi possível identificar a quantidade de um produto."
                            )

                        qtd = normalizar_valor(match_qtd.group(1))

                        if qtd <= 0 or qtd == float("inf"):
                            raise HTTPException(
                                status_code=422,
                                detail="A nota fiscal contém uma quantidade inválida."
                            )

                        # CI-022 - Validação do preço unitário
                        if preco <= 0 or preco == float("inf"):
                            raise HTTPException(
                                status_code=422,
                                detail="A nota fiscal contém um preço unitário inválido."
                            )

                        if preco > 0:
                            categoria_detectada = classificar_produto_local(nome_pendente)

                            # 🎯 CORREÇÃO CRÍTICA: Calcula o valor total do item multiplicando Qtd por Preço Unitário
                            valor_total_item = round(qtd * preco, 2)


                            itens_extraidos.append({
                                "descricao": nome_pendente,
                                "quantidade": qtd,
                                "unidade": unidade,
                                "unidade_original": unidade_original,
                                "preco": preco,
                                "valorTotal": valor_total_item,
                                "categoria": categoria_detectada
                            })

                            print(
                                f"   -> [MATCH] {nome_pendente} | "
                                f"Categoria: {categoria_detectada} | "
                                f"(Qtd: {qtd} x R$ {preco} = Total: R$ {valor_total_item})"
                            )
                        nome_pendente = None

 # 🎯 Descobre a categoria predominante da nota inteira com regras inteligentes

        # ============================================================
        # CI-022 - VALIDAÇÃO FINAL DOS PRODUTOS EXTRAÍDOS
        # ============================================================

        if nome_pendente is not None:
            raise HTTPException(
                status_code=422,
                detail="A nota fiscal contém um produto com extração incompleta."
            )

        if not itens_extraidos:
            raise HTTPException(
                status_code=422,
                detail="Nenhum produto válido foi identificado na nota fiscal."
            )

        total_produtos = sum(
            item["valorTotal"]
            for item in itens_extraidos
        )

        if not (0 < total_produtos < float("inf")):
            raise HTTPException(
                status_code=422,
                detail="O valor total dos produtos da nota fiscal é inválido."
            )

        print(
            f"[CI-022] Produtos validados: {len(itens_extraidos)} | "
            f"Total: R$ {total_produtos:.2f}"
        )
        estabelecimento_upper = estabelecimento.upper()
        texto_caps = texto_completo.upper()

        if "SUPERMERCADO" in estabelecimento_upper or "ASSAI" in estabelecimento_upper or "WMS" in estabelecimento_upper or "ATACADAO" in estabelecimento_upper or "ATACADÃO" in estabelecimento_upper:
            categoria_principal = "Mercearia"
        elif "RAIADROGASIL" in estabelecimento_upper or "DROGASIL" in estabelecimento_upper or "FARMACIA" in estabelecimento_upper or "DROGARIA" in estabelecimento_upper:
            categoria_principal = "Farmácia"
        else:
            categoria_principal = "Geral"

        # Se ainda estiver como Geral, tenta olhar os itens extraídos ou palavras-chave no texto bruto
        if categoria_principal == "Geral":
            if "DROGASIL" in texto_caps or "RAIADROGASIL" in texto_caps or "MEDICAMENTO" in texto_caps or "FARMACIA" in texto_caps:
                categoria_principal = "Farmácia"
            elif itens_extraidos:
                categorias_contagem = [item["categoria"] for item in itens_extraidos]
                if categorias_contagem:
                    # Filtra para ignorar "Outros" se houver alguma categoria específica de relevância
                    categorias_validas = [c for c in categorias_contagem if c != "Outros"]
                    if categorias_validas:
                        categoria_principal = max(set(categorias_validas), key=categorias_validas.count)
                    else:
                        categoria_principal = max(set(categorias_contagem), key=categorias_contagem.count)

        print(f"[PYTHON 🎯] Categoria principal da nota definida: {categoria_principal}")
        print(f"[PYTHON] Processamento concluído. {len(itens_extraidos)} itens processados com sucesso.")

        valores_financeiros = extrair_valores_financeiros(texto_completo)

        # ============================================================
        # CI-022 - CONSISTÊNCIA DOS VALORES FINANCEIROS
        # ============================================================

        subtotal = valores_financeiros.get("subtotal")
        desconto = valores_financeiros.get("desconto")
        valor_pago = valores_financeiros.get("valorPago")

        # Tolerância inicial para diferenças de arredondamento
        tolerancia = 0.05

        if subtotal is not None and subtotal <= 0:
            raise HTTPException(
                status_code=422,
                detail="O subtotal da nota fiscal é inválido."
            )

        if desconto is not None and desconto < 0:
            raise HTTPException(
                status_code=422,
                detail="O desconto da nota fiscal é inválido."
            )

        if valor_pago is not None and valor_pago <= 0:
            raise HTTPException(
                status_code=422,
                detail="O valor pago da nota fiscal é inválido."
            )

        if subtotal is not None:
            diferenca = round(abs(subtotal - total_produtos), 2)

            if diferenca > tolerancia:
                raise HTTPException(
                    status_code=422,
                    detail=(
                        "O total dos produtos extraídos não corresponde "
                        "ao subtotal informado na nota fiscal."
                    )
                )

        print("[CI-022] Validação financeira inicial concluída.")

        return {
            "estabelecimento": estabelecimento,
            "categoria_principal": categoria_principal,
            "dataEmissao": data_emissao_final,
            "textoBruto": texto_completo,
            "itens": itens_extraidos,
            **valores_financeiros
        }

      # CI-022 - Preserva as exceções HTTP de validação
    except HTTPException:
        raise

    # CI-022 - PDF protegido por senha
    except PDFPasswordIncorrect:
        print("[CI-022] PDF protegido por senha.")

        raise HTTPException(
            status_code=422,
            detail="O arquivo PDF está protegido por senha."
        )

    # CI-022 - Restrição de extração de texto
    except PDFTextExtractionNotAllowed:
        print("[CI-022] Extração de texto não permitida.")

        raise HTTPException(
            status_code=422,
            detail="O arquivo PDF não permite a extração de texto."
        )

    # CI-022 - PDF corrompido ou estrutura inválida
    except PDFSyntaxError:
        print("[CI-022] PDF com estrutura inválida.")

        raise HTTPException(
            status_code=422,
            detail=(
                "O arquivo PDF está corrompido "
                "ou possui uma estrutura inválida."
            )
        )

    # CI-022 - Preserva erros internos inesperados
    except Exception as e:
        print(
            f"[ERRO CRÍTICO PYTHON] "
            f"Houve uma falha no processamento: {str(e)}"
        )

        raise HTTPException(
            status_code=500,
            detail="Erro interno no processamento do PDF."
        )