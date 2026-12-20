
from normalizador import normalizar_produto


VERSAO_REFERENCIAS = "1.1.0"


PRODUTOS_REFERENCIA = {
    "Mercearia": [
        "ARROZ KICALDO",
        "ARROZ TIO JOAO",
        "FEIJAO KICALDO",
        "FEIJAO CAMIL",
        "CAFE 3 CORACOES",
        "CAFE 3C CAPP HAVANNA",
        "ACUCAR ORGANICO NATIVE",
        "ACUCAR DEMERARA ORGANICO NATIVE",
        "AZEITE DE OLIVA",
        "AZEITONA VERDE CAMPO",
        "MACARRAO DONA BENTA OVO",
        "MACARRAO DONA BENTA PENA",
        "MACARRAO INSTANTANEO NISSIN",
        "MAIONESE HELLMANNS",
        "TOMATE TRITURADO BULNEZ",
        "ALHO FRITO",
        "ALHO TRITURADO",
        "MOLHO YAKISSOBA KARU",
        "OLEO SOJA VITALIV",
        "OLEO SOJA SOYA",
        "CEREAL MATINAL NESTLE",
        "PASTA DE AMENDOIM",
        "FAGOTTINI MASSA LEVE",
        "RAVIOLLI 3 QUEIJOS",
        "GELEIA FRUTAS VERMELHAS",
        "AVEIA QUAKER",
    ],

    "Laticínios e Frios": [
        "MARGARINA DORIANA",
        "MUSSARELA TIROLEZ",
        "MUSSARELA AURORA",
        "MUSSARELA BULNEZ",
        "REQUEIJAO VIGOR TRADICIONAL",
        "CREME DE LEITE ITAMBE",
        "CREME DE LEITE NESTLE",
        "LEITE ITALAC ZERO LACTOSE",
        "IOGURTE DANONE",
        "BEBIDA LACTEA WHEY ITALAC",
        "APRESUNTADO PERDIGAO",
        "QUEIJO MUSSARELA 3 MARIAS",
    ],

    "Snacks e Doces": [
        "BISCOITO CLUB SOCIAL",
        "BISCOITO CLUB SOCIAL BIG",
        "BISCOITO CLUB SOCIAL PRESUNTO",
        "BISCOITO VITARELLA CREAM CRACKER",
        "BISCOITO VITARELLA DELICITA CRISTAL",
        "BISCOITO BAUNILHA",
        "DORITOS SWEET CHILLI",
        "BOMBOM LACTA",
        "TRUFAS TRADICIONAL",
        "SORVETE TENTAZIONE",
        "SALGADINHO ELMA CHIPS",
        "CRACKER VIVALE",
    ],

    "Higiene e Saúde": [
        "SABONETE REXONA ANTIBAC",
        "SABONETE DOVE KARITE",
        "SABONETE LIQUIDO MONANGE",
        "CREME DENTAL SENSODYNE",
        "CREME DENTAL COLGATE",
        "DESODORANTE REXONA",
        "SHAMPOO INFANTIL JOHNSON BABY",
    ],

    "Limpeza": [
        "SACO DE LIXO 60X70",
        "DETERGENTE EM PO OMO",
        "DETERGENTE EM PO MINUANO",
        "DESINFETANTE SANOL",
        "AMACIANTE DE ROUPA COMFORT",
        "AMACIANTE DE ROUPA AMACITEL",
        "TIRA MANCHAS GEL VANISH",
        "ESPONJA SCOTCH BRITE",
        "LIMPADOR PERFUMADO",
        "LIMPADOR UAU",
    ],

    "Padaria": [
        "BISNAGUINHA KIM",
        "BISNAGUITO PULLMAN",
        "PAO DE FORMA KIM",
        "PAO DE FORMA KIM TRADICIONAL",
        "PAO FRANCES",
        "PAO DE QUEIJO MASSA LEVE",
        "PAO DE QUEIJO DUDUXO",
    ],

    "Hortifruti": [
        "BANANA NANICA",
        "ABOBORA ITALIANA",
        "BATATA LAVADA",
        "CEBOLA ATACADAO",
        "MACA NACIONAL GALA",
        "PEPINO COMUM",
        "REPOLHO BRANCO",
    ],

    "Bebidas": [
        "AGUA DE COCO PURO COCO",
        "AGUA MINERAL CRYSTAL",
        "REFRIGERANTE SPRITE ZERO",
    ],

    "Utilidades": [
        "SACOLA REUTILIZAVEL ATACADAO",
        "PILHA PANASONIC",
    ],

    "Calçados": [
        "CHINELO MASCULINO HAVAIANAS TOP",
    ],

    "Pet Shop": [
        "RACAO PEDIGREE",
    ],

        "Suplementos": [
        "BWELL MAG 500MG 100 S",
    ],

    "Farmácia": [
        "NASOAR 30 ENVELO FRASC",
    ],
}


def obter_referencias():
    referencias = []

    for categoria, produtos in PRODUTOS_REFERENCIA.items():
        for produto in produtos:
            descricao_normalizada = normalizar_produto(produto)

            if descricao_normalizada:
                referencias.append({
                    "descricao": produto,
                    "descricao_normalizada": descricao_normalizada,
                    "categoria": categoria,
                })

    return referencias
