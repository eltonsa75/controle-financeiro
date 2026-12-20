
import re



def normalizar_cnpj(cnpj: str) -> str:
    """Remove a formatação e padroniza o CNPJ."""
    if not cnpj:
        return ""

    return re.sub(r"[.\s/\-]", "", cnpj).upper()


def validar_cnpj(cnpj: str) -> bool:
    """Valida CNPJs numéricos e alfanuméricos."""
    cnpj = normalizar_cnpj(cnpj)

    if not re.fullmatch(r"[A-Z0-9]{12}[0-9]{2}", cnpj):
        return False

    if len(set(cnpj)) == 1:
        return False

    def calcular_digito(caracteres, pesos):
        soma = sum(
            (ord(caractere) - 48) * peso
            for caractere, peso in zip(caracteres, pesos)
        )

        resto = soma % 11

        return 0 if resto < 2 else 11 - resto

    primeiro = calcular_digito(
        cnpj[:12],
        [5, 4, 3, 2, 9, 8, 7, 6, 5, 4, 3, 2]
    )

    segundo = calcular_digito(
        cnpj[:12] + str(primeiro),
        [6, 5, 4, 3, 2, 9, 8, 7, 6, 5, 4, 3, 2]
    )

    return cnpj[-2:] == f"{primeiro}{segundo}"




def extrair_codigo_produto(linha: str):
    """Extrai o código comercial sem perder zeros à esquerda."""
    if not linha:
        return None

    match = re.search(
        r"\(C[oó]digo:\s*([A-Za-z0-9._/\-]+)\s*\)",
        linha,
        re.IGNORECASE
    )

    if not match:
        return None

    codigo = match.group(1)

    # CI-023 - Compatibilidade com o limite do MySQL
    if len(codigo) > 100:
        return None

    return codigo


def extrair_cnpj_emitente(linhas):
    """Procura um CNPJ válido no cabeçalho da nota."""
    if not linhas:
        return None

    candidatos = set()

    padrao_cnpj = (
        r"\bCNPJ\s*:?\s*"
        r"([A-Z0-9]{2}\.?[A-Z0-9]{3}\.?"
        r"[A-Z0-9]{3}/?[A-Z0-9]{4}-?[0-9]{2})"
        r"\b"
    )

    padrao_cabecalho = (
        r"\bnota\s+fiscal\s+de\s+"
        r"consumidor\s+eletr[oô]nica\b"
    )

    padrao_consumidor = (
        r"\b(consumidor|destinat[aá]rio|cliente)\b"
    )

    # Reconstrói o texto preservando as quebras de linha.
    texto = "\n".join(linhas)

    # Neutraliza o título fiscal, inclusive quando dividido
    # em múltiplas linhas, preservando as quebras originais.
    texto = re.sub(
        padrao_cabecalho,
        lambda match: "".join(
            "\n" if caractere == "\n" else " "
            for caractere in match.group(0)
        ),
        texto,
        flags=re.IGNORECASE
    )

    for linha in texto.splitlines():

        # Encerra a busca ao chegar aos produtos.
        if re.search(
            r"\(C[oó]digo:",
            linha,
            re.IGNORECASE
        ):
            break

        # Encerra a busca na seção real do consumidor.
        if re.search(
            padrao_consumidor,
            linha,
            re.IGNORECASE
        ):
            break

        # Identifica CNPJs numéricos e alfanuméricos.
        matches = re.finditer(
            padrao_cnpj,
            linha,
            re.IGNORECASE | re.ASCII
        )

        for match in matches:
            cnpj = normalizar_cnpj(match.group(1))

            if validar_cnpj(cnpj):
                candidatos.add(cnpj)

    # Retorna somente quando não existem ambiguidades.
    if len(candidatos) == 1:
        return next(iter(candidatos))

    return None
