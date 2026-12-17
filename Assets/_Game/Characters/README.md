# Personagens

Uma pasta por personagem. Tudo o que é da personagem (corpo, animações, 1.ª pessoa e armas) vive aqui.

| Pasta | Brawler (ID de rede) | Armas (prefab em `Resources/Weapons`) |
|---|---|---|
| `Ekko` | `gunslinger` | `DualSMG` (Ekko), `Minigun` (Super) |
| `Lince` | `sniper` | `Sniper` (LinceRifle) |
| `LupusMarinus` | `artillery` | `DualExplosives` (LupusTNT) |
| `MrS` | `sprayer` | `DualSprayCans` |
| `NCage` | `trapper` | `Bow`, `Arrow` |
| `Riot` | `shotgunner` | `Shotgun` |

## Estrutura de cada personagem

```
<Nome>/
  Model/         <Nome>_Source.fbx (rig Humanoid), <Nome>_diffuse.png, <Nome>_Toon.mat
  Animations/    <Nome>@<Clip>.fbx, <Nome>_Animator.controller, máscaras
  FirstPerson/   <Nome>_FPArms.asset (malha dos braços da 1.ª pessoa)
  Weapons/       modelo 3D de cada arma, malha <Arma>_FP.asset, material e textura
  Resources/
    Characters/  <brawlerId>.prefab (3.ª pessoa) e <brawlerId>_fparms.prefab (1.ª pessoa)
    Weapons/     <Estilo>.prefab
```

- O jogo carrega os prefabs por `Resources.Load("Characters/<brawlerId>")` e `Resources.Load("Weapons/<Estilo>")`: não mudar os nomes desses ficheiros.
- `Model/`, `Animations/`, `FirstPerson/` e os prefabs em `Resources/` são gerados pelos menus:
  - **FPS-LAN → Personagens: montar os cinco modelos do elenco** (Ekko, LupusMarinus, MrS, NCage, Riot)
  - **FPS-LAN → Personagens: montar Lince (modelo + animações)**
  - **FPS-LAN → Armas: importar modelos 3D de todas as armas** / **montar sniper do Lince**
- As animações de base do elenco (idle, walk, run, jump) estão em `Lince/Animations/Procedural/`; a morte em `Lince/Animations/Lince@Death.fbx`.
- Os caminhos estão centralizados em `Assets/_Game/Editor/CharacterPaths.cs`.
- Rig: correção e verificação com os scripts em `Tools/Blender/RigFix/` e `Tools/Blender/RigAudit/`; originais em `Tools/Blender/Originals/`.

## Nova personagem
1. Criar `Characters/<Nome>/Model/<Nome>_Source.fbx` e `<Nome>_diffuse.png`.
2. Passar o FBX por `Tools/Blender/RigFix/fix_rig.py` (pesos, simetria, ossos limpos).
3. Juntá-la ao elenco em `RosterModelBuilder` (nome + brawlerId) e correr o menu de montagem.
4. Arma: modelo em `Weapons/` + entrada em `WeaponModelImporter.All()`.
