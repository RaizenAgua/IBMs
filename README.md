# IBMs

O [endereço de consulta](https://raizenagua.github.io/IBMs/) usa `ibms.json` como fonte de dados. A página é somente leitura, abre sem login e atualiza a lista ao ser reaberta ou a cada cinco minutos enquanto estiver visível.

## Editor para Windows

Abra **IBMs_Admin.exe**. O editor funciona como aplicativo do Windows e guarda o rascunho em `%LOCALAPPDATA%\IBMs\Admin`. Use **Salvar no PC** para guardar as alterações locais e **Exportar backup** para guardar uma cópia em JSON.

1. Use **Baixar do GitHub** antes de editar caso outras pessoas também publiquem. O editor pede confirmação se houver um rascunho diferente.
2. Faça as alterações na aba da categoria. Você também pode importar um JSON exportado pelo editor ou CSV UTF-8 com as colunas **SIGLA 834**, **IBM** e **CIA AÉREA**. Se o CSV não tiver a coluna **Categoria**, as linhas entram na aba selecionada.
3. Para enviar a lista aos tablets, clique em **Publicar para tablets** e confirme os totais. A atualização do GitHub Pages pode levar alguns minutos.
4. No tablet, use **Atualizar** para consultar a última versão publicada.

### Autorização de publicação

Na conta do GitHub que tem permissão de escrita neste projeto, gere um [token de acesso pessoal refinado](https://github.com/settings/personal-access-tokens/new). Escolha o proprietário `RaizenAgua`, selecione somente o repositório `IBMs` e configure **Repository permissions → Contents → Read and write**. Cole o token somente na janela **Autorização do GitHub** do editor. O editor usa o token durante o envio e não o grava.

O arquivo `ibms.json` do repositório é público, assim como a página de consulta. Publique somente os campos da tabela operacional.

## Compilar

Em Windows com .NET Framework 4.8, execute `admin\build.ps1` para gerar o executável. Com `-SeedSha` igual ao SHA do blob de `ibms.json` em `main`, o executável inclui essa versão inicial para uso offline.
