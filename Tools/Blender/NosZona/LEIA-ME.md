# NOS Zona — mapa gerado da planta base NZS

Zona de 360 × 400 m (da rotunda central ao limite sul do plano), centro em X=220121, Y=38070 da planta.

## Construir no Unity
1. Os FBX já estão em `Assets/_Game/Art/Environment/Santiago/NosZona/Models/`.
2. Menu **FPS-LAN > Mapas > Construir NOS Zona (planta NZS)**. Cria `Scenes/NosZona.unity`, `PF_NosZona` e os materiais `M_NZ_*`.
   Precisa do `PF_Gema` (já existe, construído pela Cidade Velha).

## Regenerar a partir da planta
Requisitos: Python com `bpy` (ou Blender ≥ 4.2), `ezdxf`, `shapely` ≥ 2.1.
```
python nz_extract.py PLANTA_BASE_NZS.dxf out      # lê o DXF → out/nz_layout.pkl + nz_layout.png
python nz_build.py out --render                    # → out/FBX/*.fbx, NosZona.blend, pré-visualizações
```
Para mudar a zona: `CX, CY, HALF_X, HALF_Y` no topo de `nz_extract.py`.

## O que vem da planta e o que é aproximado
- **Da planta:** ruas, passeios, ciclovias, verde urbano, praça da rotunda, lotes, estacionamentos, posição e tamanho das árvores.
- **Aproximado:** os edifícios. A planta só tem lotes e o tipo (layer); cada lote recebe um volume recuado do limite,
  com altura pelo tipo (R/chão 1 piso, duplex 2, blocos 3, multifamiliar 4, hotel 5). Lotes grandes ficam com pátio e passagem.
- **Sem relevo:** o terreno é plano.

## Conteúdo dos FBX
`NosZona_Static.fbx`: chão (`Chao_*`, `GRD_Terreno`), 81 edifícios (`Edif_*`), árvores (`Arvores_*`), colisores
(`COL_Box_Chao`, `COL_Box_Limite_*`, `COL_Tri_Edificios`, `COL_Tri_Arvores`), 10 spawns ao centro, 48 `WP_*`.
`NosZona_GemGenerator.fbx`: `GEN_Emissor_Base`, `GEM_Spawn` e 14 `GEM_Land_*` (esconderijos possíveis da gema).
≈ 71 mil triângulos visíveis.
