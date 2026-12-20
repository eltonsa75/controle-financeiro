
# ============================================================
# COMPRAS INTELIGENTES
# CI-023 - Normalizacao das unidades de medida
# ============================================================

import re
from typing import Optional, Tuple

VERSAO_UNIDADES = "1.1.1"


MAPA_UNIDADES = {
    # Unidades
    "UN": "un",
    "UN9": "un",
    "UND": "un",
    "UND9": "un",
    "UNID": "un",

    # Peso
    "KG": "kg",
    "KG9": "kg",
    "G": "g",
    "GR": "g",

    # Volume
    "L": "lt",
    "LT": "lt",
    "ML": "ml",

    # Pecas
    "PC": "pc",
    "PÇ": "pc",

    # Caixas
    "CX": "cx",
    "CXA1": "cx",

    # Pacotes
    "PCT": "pct",
    "PCT9": "pct",

    # Unidades comerciais
    "PTE": "un",
    "PTE9": "un",
    "LTA9": "un",
    "FRC9": "un",
    "AM": "un",

    # Duzias
    "DZ": "dz",

    # Bandeja
    "BDJ": "un",
    "BDJ9": "un",
}


def normalizar_unidade(
    unidade_original: Optional[str]
) -> Optional[str]:
    """
    Converte a unidade comercial para o padrao do sistema.

    Unidades desconhecidas retornam None.
    """

    if not unidade_original:
        return None

    unidade_original = unidade_original.strip().upper()

    return MAPA_UNIDADES.get(unidade_original)


def extrair_unidade(
    linha: str
) -> Tuple[Optional[str], Optional[str]]:
    """
    Retorna a unidade original e a unidade normalizada.
    """

    if not linha:
        return None, None

    match_unidade = re.search(
        r"\bUN\s*:\s*([A-Z0-9Ç]+)\b",
        linha,
        re.IGNORECASE
    )

    unidade_original = (
        match_unidade.group(1).upper()
        if match_unidade else None
    )

    unidade = normalizar_unidade(unidade_original)

    return unidade_original, unidade
