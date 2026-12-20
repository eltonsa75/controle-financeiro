import pytest

from classificador import classificar_produto_detalhado


@pytest.mark.parametrize(
    "descricao,categoria_esperada",
    [
        ("CHIN MASC HAV TOP AT", "Calçados"),
        ("PAPEL HIG.PERSONAL VIP FTAQ L24P22", "Higiene e Saúde"),
        ("TRUFAS TRADICIONAL", "Snacks e Doces"),
        ("GELEIA F. VERMELHAS", "Mercearia"),
        ("MAION.HELLMANNS", "Mercearia"),
        ("SH.INF.JOHNSON BABY", "Higiene e Saúde"),
        ("SORV TENTAZIONE NOBR", "Snacks e Doces"),
        ("HF.MIX FRUTAS SECAS FAZENDA", "Mercearia"),
        ("RF.BOV.MOIDA CHULETAO CONG.", "Açougue"),
        ("DES.OLD SPICE AERO VIP PROM.", "Higiene e Saúde"),
        ("LIMP.UAU", "Limpeza"),
        ("DESOD.SECAR AERO BAMBOO", "Limpeza"),
        ("MARG.DORIANA", "Laticínios e Frios"),
        ("REQ.VIGOR TRAD", "Laticínios e Frios"),
        ("PILHA PANASON.PQL8P", "Utilidades"),
        ("ACUC.C.ORGAN.NATIVE", "Mercearia"),
        ("AVEIA QUAKER", "Mercearia"),
        ("SARD.G.COSTA PQ TOM.", "Mercearia"),
        ("ACU.DEMER.ORG.NATIVE", "Mercearia"),
        ("COLA INST.SUPER BONDER", "Utilidades"),
        ("HF.REPOLHO BCO", "Hortifruti"),
        ("HF.PESSEGO NACIONAL", "Hortifruti"),
        ("SACOLA RET.ATACADAO", "Utilidades"),
        ("SACOLA INSTITUCIONAL CINZA 60X70", "Utilidades"),
    ],
)
def test_reclassificacao_produtos_historicos(
    descricao,
    categoria_esperada
):
    resultado = classificar_produto_detalhado(descricao)

    assert resultado["categoria"] == categoria_esperada