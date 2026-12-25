# Como trabalhamos com o Git

Equipa no repositório: **Nico** (team leader, integra e valida), **Ryan** (gameplay e rede), **Fragoso** (sistemas e progressão).
Quem é dono de cada pasta: ver [`ESTRUTURA_REPO.md`](ESTRUTURA_REPO.md).

Desde 25/12/2026 o fluxo é simples: a `main` é a única versão oficial, e cada tarefa vive num ramo curto que é apagado depois de entrar na `main`.

## Ramos e marcas

| Ramo ou marca | Para quê | Dura |
|---|---|---|
| `main` | Versão oficial: sempre jogável; dela saem todas as builds e lançamentos. **Só o Nico faz merge para aqui**, depois de testar. | Sempre |
| `plataforma/android` | Controlos táteis sobre a `main`, até à fase Android (3.º trimestre de 2027) | Até ao Android |
| `<pessoa>/<tarefa>` (ex.: `ryan/salas-ranked`, `fragoso/loja-skins`) | Uma tarefa de cada vez | Apagado depois de entrar na `main` |
| Tags `v0.1.0`, `v0.2.0`… | O que foi para os jogadores em cada versão | Sempre |
| Tags `arquivo/…` | Histórico antigo guardado (ramos de 2026 que já não se usam) | Sempre |

Ninguém faz commit diretamente na `main` (exceto o Nico ao juntar).

## Preparar o PC (uma vez)

```bash
git clone https://github.com/Madbug1401/Copia_brawl_stars.git
cd Copia_brawl_stars

# Merge inteligente de cenas/prefabs do Unity
git config merge.unityyamlmerge.driver "\"C:/Program Files/Unity/Hub/Editor/6000.6.0f1/Editor/Data/Tools/UnityYAMLMerge.exe\" merge -p %O %B %A %A"
```

O trailer da História (`Assets/StreamingAssets/Trailers/story_trailer.mp4`, 255 MB) não está no GitHub: pede-o ao Nico e põe-no nessa pasta.

## O dia a dia

1. **Começar uma tarefa:** fecha o Unity e cria um ramo a partir da `main` atual:
   ```bash
   git checkout main
   git pull origin main
   git checkout -b ryan/salas-ranked
   ```
2. **Trabalha só nessa tarefa** e testa na tua cena `Scenes/Sandbox/<Nome>_Test.unity`.
3. **Commits pequenos e frequentes**, com mensagem clara em português:
   ```bash
   git add <ficheiros>          # nunca "git add ." sem olhar para o git status
   git commit -m "Salas ranked: lista com filtro por modo"
   git push origin ryan/salas-ranked
   ```
4. **Tarefa longa:** traz a `main` para o teu ramo de vez em quando (`git fetch origin` e `git merge origin/main`).
5. **Quando estiver pronto**, avisa o Nico ("está pronto em `ryan/salas-ranked`: X").

## Juntar à main (Nico)

```bash
git checkout main
git pull origin main
git fetch origin
git merge --no-ff origin/ryan/salas-ranked      # um ramo de cada vez
# abrir Unity → sem erros na consola → testes EditMode e PlayMode → Play
git push origin main
git push origin --delete ryan/salas-ranked      # o ramo da tarefa já não é preciso
```

Se o merge der conflito e não for óbvio, **não forces**: `git merge --abort` e resolvam juntos.

## Lançar uma versão (Nico)

1. Build com **FPS-LAN ▸ Build Windows (substituir pasta 'build windows')**: sai sempre para `build windows/CHIEFS&GEMS.exe`.
2. Atualizar `build windows/VERSAO.txt` (data, commit, novidades, testes).
3. Marcar o commit: `git tag v0.1.0` e `git push origin v0.1.0`.

## Checklist antes de cada commit

- [ ] O Unity está sem erros vermelhos na consola.
- [ ] Testei na minha cena Sandbox (Play).
- [ ] `git status` só mostra ficheiros da **minha** tarefa (+ os respetivos `.meta`).
- [ ] Não incluí `ProjectSettings/`, `Packages/` nem `Scenes/Arena.unity` (só o Nico).
- [ ] Cada ficheiro novo vai com o seu `.meta`.
- [ ] Nada de builds, vídeos, PSD ou modelos brutos (vão para o Drive).

## Antes de juntar à main

- [ ] Testes EditMode e PlayMode todos a passar.
- [ ] Testado no editor, com o que mudou descrito nas mensagens dos commits.

## Quando algo corre mal

| Problema | O que fazer |
|---|---|
| Alterações em `ProjectSettings/` que não fizeste | `git checkout -- ProjectSettings/` (com o Unity fechado) |
| Conflito numa cena/prefab | Confirma que configuraste o UnityYAMLMerge; se persistir, fica com a versão de quem é dono e refaz a tua parte |
| `index.lock: File exists` | Fecha outros programas Git; apaga `.git/index.lock` |
| Unity mostra scripts em falta depois do pull | Fecha e reabre o Unity; se persistir, avisa o Nico |
| Unity abre em "Safe Mode" | Há erros de compilação: corrige-os, depois **Safe Mode ▸ Exit Safe Mode** |

## Cópia de segurança

O backup completo do repositório de 25/12/2026 (todos os ramos de 2026) está no PC do Nico, em `Documents\Skydive\FPS-LAN-backup-2026-12-25`, com um `MANIFESTO.txt` que diz como restaurar qualquer ramo.
