# PhoneBox GT-7304

Painel de controle e telemetria local estilo Stream Deck otimizado para tablets Android antigos (como o **Genesis GT-7304**, resolução 1024×600, WebView antigo).

## Recursos

- **Home:** Relógio, data, clima local, player de mídia (Spotify / YouTube / controle de volume) e 4 cards em tempo real (**CPU**, **GPU**, **RAM & Discos**, **Rede + Ping**).
- **Principal:** Grade 5×3 de atalhos personalizáveis (mic, captura de tela, apps do PC, Antigravity IDE / Antigravity, editor web).
- **OBS & Live:** Atalhos dedicados para cenas, gravação, replay e áudio.
- **Antigravity:** Controles de aprovação/atalhos da IDE, lista de modelos configurável e consumo em tempo real (`agy -p "/usage" --output-format json`).
- **Processos:** Lista de processos ativos ordenáveis por **CPU %** ou **RAM MB**.
- **Foco:** Timer Pomodoro + bloco de **Notas Rápidas** salvo em `notes.txt`.
- **Clima & Alertas:** Previsão detalhada, histórico de notificações/alertas e limpeza do tablet via ADB.
- **Bandeja do Windows (`PB`):** O `IniciarPhoneBox.exe` roda em segundo plano na área de notificação com visualizador de logs e opção para encerrar o servidor.

## Capturas de Tela (Genesis GT-7304 · 1024×600)

### Home
![Home](screenshots/01_home.png)

### Principal (Grade 5×3)
![Principal](screenshots/02_principal.png)

### OBS & Live
![OBS e Live](screenshots/03_obs_live.png)

### Antigravity (Ações, Modelos & Consumo em Tempo Real)
![Antigravity](screenshots/04_antigravity.png)

### Processos
![Processos](screenshots/05_processos.png)

### Foco (Pomodoro & Notas)
![Foco](screenshots/06_foco.png)

### Clima & Alertas
![Clima e Alertas](screenshots/07_clima_alertas.png)

## Como compilar e executar (Windows)

Requisitos: Windows com `.NET Framework 4.x` (`csc.exe` em `C:\Windows\Microsoft.NET\Framework64\v4.0.30319`).

1. Execute o servidor diretamente via PowerShell (compila `PhoneBoxServer.exe` e `AgHook.exe` automaticamente):
   ```powershell
   .\iniciar_phonebox.ps1 -Port 8765
   ```
2. Para compilar o inicializador de bandeja (`IniciarPhoneBox.exe`) sem janela de console:
   ```powershell
   C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe /nologo /optimize+ /target:winexe /reference:System.Windows.Forms.dll /reference:System.Drawing.dll /out:IniciarPhoneBox.exe IniciarPhoneBox.cs
   ```
3. Abra no tablet (ou navegador): `http://<IP_DO_PC>:8765` (editor de botões em `/editor`).

## Créditos e Colaboradores

- **Inspiração:** Baseado no [PhoneBox](https://github.com/ersinkoc/phonebox) de [@ersinkoc](https://github.com/ersinkoc), adaptado em versão leve (ES5 + servidor `.NET Framework 4`) para rodar em tablets Android antigos como o Genesis GT-7304.
- **Colaborador:** Desenvolvido com auxílio do **Google Antigravity** (assistente de programação com IA), que colaborou na arquitetura, otimização para WebView legado, integração de telemetria e documentação.
