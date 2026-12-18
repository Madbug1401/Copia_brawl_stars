# Build Android — controlos táteis

O jogo corre em Android com controlos táteis próprios, na disposição habitual dos FPS de telemóvel.
Os controlos ligam-se sozinhos no telemóvel; no PC continuam o teclado/rato e o comando.

## Controlos (disposição por defeito)

| Onde | Controlo | O que faz |
|---|---|---|
| Esquerda | Joystick (flutuante) | Andar. Aparece onde o polegar toca na metade esquerda. Empurrar **para cima, além da borda** = correr. |
| Esquerda, em cima | FIRE (esquerdo) | Disparar com o polegar esquerdo. |
| Esquerda | SPRINT | Correr (fica ligado até parar de andar para a frente). |
| Direita (resto do ecrã) | Arrastar | Olhar / apontar. |
| Direita | FIRE (grande) | Disparar. Arrastar o dedo sem o levantar também aponta. |
| Direita | AIM | Mirar (luneta no Lince). Por defeito um toque liga/desliga (muda-se para "manter"). |
| Direita | JUMP / CROUCH | Saltar. Agachar com um toque (outro toque levanta); a correr faz slide. |
| Direita | KNIFE | Facada (corpo-a-corpo). |
| Direita | SUPER | Super; o botão enche com a carga e pulsa quando está pronto. |
| Direita | REVIVE | Reanimar (só aparece no cooperativo). |
| Baixo | PET | Dar comida ao pet (só com pet equipado). |
| Cima, esquerda | MENU · SCORE · SPRAY | Pausa · placar (manter) · roda de sprays (manter e arrastar). |
| Direita | THERMAL | Luneta térmica (só com o Lince). |
| (escondidos) | LEAN ◀ ▶ | Inclinar; mostram-se no editor da disposição. |

**Disparo automático** (opcional): dispara sozinho enquanto a mira estiver num inimigo ao alcance da arma.

## Definições ▸ TOUCH

- Controlos táteis: AUTO (só em telemóvel) / ON (também no PC, o rato faz de dedo, para testar) / OFF.
- Sensibilidade do olhar, inverter eixo vertical.
- Modo de disparo: MANUAL / AUTO-FIRE.
- Botão de mirar: HOLD / TOGGLE.
- Joystick FIXED / FLOATING.
- Tamanho e opacidade dos botões.
- **EDIT LAYOUT**: ecrã inteiro para arrastar cada controlo, mudar o tamanho de cada um (− / +),
  mostrar/esconder, e repor. Fica guardado no telemóvel.

Os ícones são desenhados por código (`TouchIcons.cs`): não há imagens a importar.

## Como gerar o APK

1. Unity Hub ▸ Installs ▸ (Unity 6000.6 do projeto) ▸ **Add modules** ▸ **Android Build Support**
   (com *OpenJDK* e *Android SDK & NDK Tools*).
2. No Unity: menu **FPS-LAN ▸ Build Android APK**. Troca a plataforma para Android (a primeira vez demora),
   acerta as definições (horizontal, IL2CPP + ARM64, Internet) e grava `build android/CHIEFS-GEMS.apk`.
   - Com o telemóvel ligado por USB (depuração USB ativa): **FPS-LAN ▸ Build & Run Android**.
   - Linha de comando:
     `Unity -batchmode -quit -projectPath . -buildTarget Android -executeMethod FPSLAN.EditorTools.MobileBuildSupport.BuildAndroidPlayer`
3. Copiar o APK para o telemóvel e instalar (aceitar "instalar apps de origem desconhecida").

Para testar os controlos sem telemóvel: no Editor, **Window ▸ General ▸ Device Simulator** (envia toques),
ou SETTINGS ▸ TOUCH ▸ **ON** e usar o rato como dedo.

## Rede

LAN: o telemóvel e o PC têm de estar na mesma rede Wi-Fi; o host mostra o IP, os outros escrevem-no.
Porta UDP 7777. O online (salas públicas / relay) funciona igual ao PC.

## Notas

- No telemóvel o jogo começa na qualidade gráfica mais baixa e a 60 FPS; muda-se em SETTINGS ▸ GRAPHICS.
- A resolução de ecrã do PC não se aplica no telemóvel (usa sempre o ecrã nativo).
