# Caderno

App de notas com caneta para Windows, leve e simples, inspirado no jeito de usar do Samsung Notes. É um único executável de cerca de 52 KB, feito em C#/WPF, que usa só o que já vem no Windows.

![Tela principal do Caderno](docs/tela-principal.png)

![Nota em papel escuro quadriculado](docs/papel-escuro.png)

## Recursos

- Caneta com pressão, marca-texto e borracha (traço inteiro ou parcial)
- Rabisque por cima de um traço com a caneta (zigue-zague) para apagá-lo
- Seleção por laço para mover, redimensionar, recolorir e apagar
- Formas: linhas, retângulos e círculos feitos à mão ficam retos
- Caixas de texto e imagens (inclusive coladas com Ctrl+V)
- Papel liso, pautado, quadriculado ou pontilhado, em branco, creme ou escuro
- Várias páginas, pastas, busca, notas fixadas e salvamento automático
- Exportação para PDF e PNG
- O dedo rola a página e a caneta escreve

## Download

**[Baixar o Caderno.exe](https://github.com/nilberthsouza/caderno/releases/latest/download/Caderno.exe)**

É só baixar e abrir, sem instalar nada. Precisa do Windows 10 ou 11 com .NET Framework 4.8. O executável não tem assinatura digital, então o Windows pode mostrar o aviso do SmartScreen. Nesse caso, clique em "Mais informações" e depois em "Executar assim mesmo".

## Compilar e instalar pelo código

Precisa do Windows 10 ou 11 com .NET Framework 4.8. No PowerShell, dentro da pasta do projeto:

```powershell
powershell -ExecutionPolicy Bypass -File .\compilar.ps1
```

```powershell
powershell -ExecutionPolicy Bypass -File .\instalar.ps1
```

O app é instalado em `%USERPROFILE%\Apps\Caderno`, com atalhos na Área de Trabalho e no Menu Iniciar. Não precisa de administrador.

## Onde ficam as notas

Em `%USERPROFILE%\Documents\Caderno`. Não há sincronização nem backup automático, então copie essa pasta para guardar suas notas.

## Atalhos

| Tecla | Ação |
|---|---|
| P / M / E | Caneta / marca-texto / borracha |
| S / T | Seleção / texto |
| Ctrl+N | Nova nota |
| Ctrl+Z / Ctrl+Y | Desfazer / refazer |
| Ctrl+V | Colar imagem ou traços |
| Ctrl+0 | Ajustar à largura |
| Ctrl + roda do mouse | Zoom |

## Limitações

Não importa PDF nem arquivos do Samsung Notes, não grava áudio e não converte manuscrito em texto.
