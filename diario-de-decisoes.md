# Hexa Save: Diário de decisões

D1: O módulo e o jogo ficam separados. HexaSave/ não sabe que DemoGame/ existe. No futuro, essa pasta pode virar um pacote reutilizável em outros jogos.  
D2: A composição fica dentro do jogo, não do módulo. Quem decide quais peças montar é a aplicação final. Pense numa fábrica de carros: quem monta o carro é a fábrica, não o motor. Outro jogo que use o HexaSave terá sua própria composição.  
D3: Cada adapter tem seu próprio asmdef. Na Sprint 2, só o asmdef do adapter UGS vai referenciar o SDK da Unity Gaming Services. O SDK fica isolado ali dentro e não contamina o resto do projeto.  
D4: PlayerProgress é genérico, com conteúdo opaco e metadados de sincronização. A alternativa descartada foi o modelo específico do jogo demo, porque impediria o reuso do módulo.  
D5: conceitos do domínio são modelados como Value Objects, não como primitivos.  
D6: o domínio é imutável.  
D7: hora e dispositivo vêm de fora.  
D8: violações de regra geram DomainException.  
D9: Version virou SaveVersion. Mudei o nome porque o .NET já tem um System.Version. Na Etapa 3, qualquer arquivo com using System; e using HexaSave.Domain.Progress; teria um erro de nome ambíguo (CS0104).  
D10: os ports pertencem à camada Application e falam a língua do domínio (Inversão de Dependência).  
D11: os ports são assíncronos e usam Task, não Awaitable, para manter o núcleo livre da UnityEngine.  
D12: os adapters traduzem falhas de infraestrutura para PersistenceUnavailableException  .
D13: tempo e dispositivo são ports (IClock e IDeviceInfo).  
D14: o jogo só conversa com casos de uso, que devolvem objetos do domínio. A alternativa de DTOs de saída foi descartada pela simplicidade.  
D15: a ausência de save é representada por null, conforme o contrato documentado no ISaveRepository.  
D16: async/await sem ConfigureAwait(false). Em bibliotecas .NET comuns, é recomendado usar ConfigureAwait(false). Aqui deixei de fora de propósito. Na Unity, depois de um await, o código precisa voltar à thread principal, porque os adapters vão chamar APIs da Unity e o SDK do UGS, que só funcionam nela. Com o ConfigureAwait(false), a continuação poderia rodar em outra thread e causar erros difíceis de rastrear.  
D17: Pure DI: montagem manual, sem container (VContainer ou Zenject), pela transparência e pelo valor de aprendizado. Reavaliar se o grafo de objetos crescer muito.  
D18: Formas de injeção: por construtor nas classes C# puras e por método (Construct) nos MonoBehaviours, porque a Unity os cria sem parâmetros.  
D19: Ciclo de vida: um único grafo por sessão, criado no Awake do bootstrapper com ordem de execução prioritária. Cada adapter tem uma única instância, compartilhada.  
D20: Adapters de plataforma em asmdef próprio: relógio e dispositivo ficam em HexaSave.Adapters.Platform, separados dos provedores.  
D21: Adapters em memória antecipados: versão mínima criada na Etapa 4 para validar a composição. Os testes e a simulação de falhas ficam na Etapa 6.  
D22: Contrato do leaderboard refinado: uma entrada por jogador, com a melhor pontuação; empate favorece quem pontuou primeiro. Motivação: Princípio da Substituição de Liskov.  
D23: Provedor escolhido por ScriptableObject: o HexaSaveSettings permite trocar o provedor sem recompilar. Os valores do enum são explícitos e nunca reordenados.  
D24: Um arquivo JSON por jogador, em persistentDataPath/HexaSave/saves/. O nome do arquivo é o PlayerId escapado com Uri.EscapeDataString.  
D25: DTO e mapper próprios do adapter, ambos internal. O domínio continua sem nenhum atributo de serialização.  
D26: JsonUtility em vez de Newtonsoft: já vem com a Unity, sem instalar pacote. Exige campos públicos, e as datas são gravadas como texto ISO 8601 (“O”) com cultura invariante.  
D27: schemaVersion no arquivo, para permitir migrações futuras de formato.  
D28: Escrita atômica (temporário, depois troca) com recuperação de escrita interrompida na leitura.  
D29: Save ilegível é isolado, nunca apagado: a leitura devolve null e registra um aviso. Falhas de disco continuam virando PersistenceUnavailableException.  
D30: Diretório base injetado pelo construtor: a composição informa o persistentDataPath, e o adapter fica testável com uma pasta temporária.  
D31: A composição combina adapters por port: o provedor Local usa save e identidade locais, com leaderboard em memória até o UGS chegar.  
D32: Testes em EditMode: o núcleo não depende da Unity, então não precisa de cena. Os testes rodam em segundos.  
D33: Padrão AAA e nomes Método_Cenário_Resultado, para que um teste falhando se explique pelo próprio nome.  
D34: Testes async Task com AsyncAssert em vez de Assert.ThrowsAsync, que pode congelar o editor, conforme a documentação da Unity.  
D35: Testes de contrato abstratos por port: toda implementação herda a mesma bateria de testes, o que torna o Princípio de Liskov verificável.  
D36: Adapters em memória completos (ManualClock e FixedDeviceInfo). Dublês de falha ficam só na pasta de testes.  
D37: Object Mother (TestData) para os dados de teste, com parâmetros opcionais.  
D38: Testes do adapter local usam uma pasta temporária isolada por teste e JSON escrito à mão.  
D39: A cobertura é medida apenas em Domain e Application, com meta de 70% ou mais.  
D40: O jogo “Hexa Dodge”: esquiva com progressão (moedas, escudo e recorde). Cada mecânica foi escolhida para exercitar um caso de uso do HexaSave.  
D41: Dados do jogo em DemoSaveData: JSON via JsonUtility, guardado dentro do SaveData opaco, com versão de formato própria e decodificação tolerante.  
D42: PlayerProfile em C# puro: concentra as regras de progressão e a ponte com entrar, carregar e salvar. Os MonoBehaviours ficam finos.  
D43: View passiva mais controlador: a DemoUi só mostra e emite eventos; o DemoGameController decide. É um MVP simplificado, com a interface como adapter condutor do jogo.  
D44: Colisão por distância entre círculos em vez do Physics2D: sem configurar corpos e camadas, e suficiente para formas simples.  
D45: Novo Input System pela API de dispositivos (Keyboard e Pointer): padrão do Unity 6, e o Pointer cobre mouse e toque.  
D46: Quando salvar: no fim da partida, na compra e ao mudar o nome. O ranking é enviado depois do save, com tratamento de falha independente. A interface trava durante operações assíncronas.  
D47: Instantiate/Destroy sem pooling, pelo escopo. Pooling fica como melhoria futura.  
D48: O bootstrapper injeta no DemoGameController, que substitui o smoke test. O jogo recebe o nome do provedor só como texto, para exibição.  
D49 – Modelo C4: níveis 1 e 2 na Sprint 1, nível 3 no R12; o nível 4 é dispensado (o código e a Figura 7 cumprem o papel).  
D50 – Diagramas em duas formas: PNG para o relatório e Mermaid no Markdown, como diagrama versionado no Git.   
D51 – Elementos planejados tracejados, para documentar o alvo sem confundi-lo com o estado atual.  
D52 – ADRs no formato de Nygard, numerados, imutáveis, em docs/decisions/. Decisões menores continuam no diário.  
D53 – Documentação em docs/ na raiz do repositório, fora de Assets/.  
D54 – Fim de sprint marcado com tag anotada no Git (sprint-1).   
D55 – Replanejamento da Sprint 2: Sprint 2 de 15 a 20/11, Sprint 3 de 21 a 25/11 e fechamento de 26 a 29/11. R07 reestimado para 5 h; R11 absorvido pelo R10; R15, R18 e a reserva F4 cancelados. A H5 vai para Próximos passos.  
D56 – R07 dividido em duas etapas: primeiro o login anônimo, que valida a integração com o UGS; depois a conta com usuário e senha.  
D57 – Adapter UGS em asmdef próprio (HexaSave.Adapters.Ugs), o único que referencia os pacotes do UGS.  
D58 – Inicialização do UGS sob demanda e compartilhada (UgsServices), com nova tentativa após falha e reset dos campos estáticos ao entrar no Play Mode.  
D59 – O adapter não duplica o estado do provedor: CurrentPlayer e IsSignedIn são lidos do SDK.  
D60 – Erros do UGS (RequestFailedException, que inclui AuthenticationException, e ServicesInitializationException) são traduzidos para PersistenceUnavailableException.  
D61 – Migração incremental (Strangler Fig): o provedor Ugs combina login UGS, save local e ranking em memória até o R08 e o R09.  
D62 – O módulo descreve a própria composição (HexaSaveModule.Description) para o rodapé e o Console.  
D63 – Limitação registrada: sem rede ao abrir o jogo, o login do UGS falha mesmo com sessão guardada. Será tratada no R10.  
D64	Contas num port próprio, IAccountService	ISP: salvar e pontuar só precisam do jogador atual	Ampliar o IAuthService (todos os adapters de login teriam que implementar contas).  
D65	Vincular mantém o PlayerId; entrar troca de jogador e abandona o convidado do aparelho, com aviso na tela	Vincular sem migrar dados é o comportamento do UGS; juntar progressos é resolução de conflitos (R15)	Mesclar automaticamente os dois progressos.  
D66	Provedor sem contas recebe um Null Object (UnavailableAccountService)	O jogo trata todos os provedores igual, sem if (null)	Passar null e checar no jogo.  
D67	Erros corrigíveis pelo jogador = AccountException com Reason e mensagem para a tela; regras de formato ficam no adapter	Cada provedor tem regras próprias; a Application só exige “não vazio”	Validar tamanho e símbolos na Application (amarraria o contrato ao UGS).  
D68	No UGS, entrar com sessão aberta = SignOut() sem limpar o token e, se falhar, SignInAnonymouslyAsync para restaurar	Cumpre “a sessão anterior é preservada”	SignOut(true): perderia o convidado em caso de senha errada.  
D69	Status de conta consulta GetPlayerInfoAsync quando o Username vem vazio	Ao retomar a sessão por token, o SDK pode não trazer o nome	Confiar só no cache (contas apareceriam como convidado).  
D70	DemoGameDependencies como objeto de parâmetros do Construct	Assinatura estável e dependências do jogo listadas num só lugar	Construct com nove parâmetros.  
D71	PlayerProfile.InitializeAsync reinicia o estado antes de entrar	Permite trocar de conta sem herdar dados do jogador anterior	Recriar o PlayerProfile (o controller teria que guardar os casos de uso de novo).  
D72	A senha nunca aparece: ToString oculto, campo Password, limpeza após cada tentativa; texto puro só no adapter em memória	Higiene básica de segurança.  
D73	Nome de usuário não diferencia maiúsculas (contrato); o adapter em memória foi ajustado	Documentação do UGS; o dublê de teste precisa ser fiel ao provedor real	Deixar cada adapter decidir (teste passaria em memória e falharia no UGS).    
D74	O progresso inteiro numa única chave (hexasave_progress)	Cada gravação é atômica; não há estado meio novo, meio velho	Uma chave por campo (moedas, nome…).  
D75	DTO próprio do adapter UGS, com schemaVersion, mesmo sendo igual ao do Local	Cada adapter é dono do seu armazenamento; evita acoplar Ugs → Local	Reaproveitar o PlayerProgressDto.  
D76	Gravar o DTO como objeto (o SDK serializa) e ler com GetAsString() + JsonUtility no nosso mapper	Valor legível no Dashboard; erros de conversão com exceções nossas e testáveis	GetAs<T>(), que lança uma exceção interna do SDK.  
D77	Precondição escrita no ISaveRepository: o PlayerId é o do jogador autenticado; o UGS recusa outro com ArgumentException	O Cloud Save só acessa o próprio jogador; falhar alto é melhor que gravar no lugar errado	Ignorar o PlayerId recebido.  
D78	Quarentena na nuvem = mover (copiar para hexasave_progress_corrupted_<data>_<guid> e remover a original)	Bug encontrado na simulação: só copiar gerava uma cópia por leitura, porque o caso de uso lê antes de gravar	Copiar e deixar a original.  
D79	Sem subclasse do teste de contrato para o UGS em EditMode; cobertura = testes do mapper (via InternalsVisibleTo) + roteiro manual E1–E6	Precisaria de rede e projeto vinculado, e o contrato tem testes com vários jogadores	Testes de integração contra o serviço real (ficam para Próximos passos).  
D80	Sem write lock (o SDK oferece) por enquanto	Gravações concorrentes de dois aparelhos são o tema do R15 (conflitos)	Ativar agora, sem a regra de resolução definida.  
D81: sem migração automática Local → Cloud Save (fica em Próximos passos).  
D82	Ranking criado no Dashboard com ID = leaderboardKey, Highest to lowest e Best score; o adapter confia na configuração	No UGS, “manter a melhor” é configuração do ranking, não chamada de API	Ler a pontuação atual e só enviar se for maior (duas chamadas e condição de corrida).  
D83	Precondição no ILeaderboardService: o adapter recusa outro PlayerId	O SDK sempre grava no jogador da sessão; ignorar esconderia o erro	Manter “pode ignorar” (texto antigo).  
D84	D22 relaxada: a ordem entre empatados passa a ser definida pelo provedor; o teste foi para o adapter em memória	O UGS desempata por PlayerId e troca o horário; compensar no cliente falharia na fronteira da página; nenhum consumidor depende da regra	Reordenar empatados no adapter.  
D85	DisplayName no metadata, com fallback metadata → PlayerName → “Jogador”	Mantém “nome por pontuação” do domínio sem mexer no perfil da Authentication	Usar o PlayerName do UGS como nome.  
D86	Posição = índice da lista + 1	A base do campo Rank do SDK não é documentada; a ordem é	Usar Rank ou Rank + 1.  
D87	Linhas fora do domínio são omitidas sem renumerar as outras, com aviso no Console	Dados inseridos por fora não derrubam a tela, e as posições continuam reais	Lançar exceção ou renumerar.  
D88	Ranking inexistente = PersistenceUnavailableException com a instrução de correção	É erro de configuração do projeto; o jogo segue e o Console explica	Devolver lista vazia (esconderia o erro de configuração).  
D89	Consulta sem sessão = PersistenceUnavailableException	O UGS exige sessão até para leitura; o jogo mostra “indisponível” e não “erro inesperado”	Exigir login no GetTopScoresUseCase (mudaria a Application por causa de um provedor).  
D90	O mapper recebe valores simples, não LeaderboardEntry	Testes independentes do SDK e sem referência ao pacote	Construir objetos do SDK nos testes.  
D91	AchievedAt vem do horário do servidor (UpdatedTime), convertido para UTC	O provedor controla esse campo; é mais confiável que o relógio do aparelho	Guardar o horário do cliente no metadata.  
D92	Offline-first como decorators de ISaveRepository e IAuthService, num assembly próprio sem Unity	Casos de uso e jogo intactos; reaproveitável com a API da Sprint 3; testável sem cena	Lógica nos casos de uso; dentro do adapter UGS.  
D93	Fila coalescida: uma pendência por jogador	Cada save é o progresso inteiro; só o mais novo importa	Fila com cada gravação.  
D94	Pendência guarda a versão-base da nuvem	Detecta que outro aparelho gravou nesse meio-tempo	Comparar só versões ("o maior vence"), que apagaria o outro aparelho.  
D95	Marcar a pendência antes de gravar (write-ahead)	Queda no meio deixa pendência a mais, nunca a menos	Marcar depois de gravar.  
D96	Confirmação perdida reconhecida por "mesma cópia" (versão, dados, horário, aparelho)	Evita reenvio e conflito falso	Reenviar sempre.  
D97	Em conflito, nada é sobrescrito; o jogo segue com a cópia local e o watcher pausa	Sem perda de dados; a escolha é do R15	Escolher um lado automaticamente.  
D98	Uma operação por vez (SemaphoreSlim)	Impede que a sincronização apague a pendência de um save feito no meio dela	Paralelismo com controle de versões (mais complexo).  
D99	O save tenta enviar na hora	Online, a nuvem fica em dia imediatamente	Só o watcher envia (atraso de até 10 s).  
D100	Login offline com o último jogador do aparelho; a primeira execução exige rede; a identidade não muda no meio da partida	Permite salvar offline sem misturar jogadores	Criar um jogador provisório offline (exigiria fundir contas).  
D101	Reconexão por um watcher na composição (a cada 10 s, só se necessário), criado com AddComponent	Única peça que precisa da Unity; cena inalterada	Eventos de conectividade da plataforma (pouco confiáveis).  
D102	Cópia do aparelho em offline-first/, separada	Não mistura com o provedor Local nem com saves antigos	Reaproveitar a pasta saves/.  
D103	Nuvem vazia + cópia local sem pendência → reenvia	Recupera da quarentena e de exclusões acidentais	Aceitar a nuvem vazia.  
D104	Ranking offline sem fila (mensagem "Sem sessão")	O critério do R10 é o save; a fila de pontuações vai para Próximos passos	Outbox de pontuações agora.  
D105	Chave offlineFirst no HexaSaveSettings, ligada por padrão	Permite comparar os dois modos e desligar se necessário	Offline-first fixo.  
D106	Log por Action<string> injetado	O assembly sem Unity escreve no Console pela composição	Referenciar a Unity só para logar.  
D107	Dublês de falha no assembly de testes: rede simulada por aparelho, nuvem não confiável sobre um servidor em memória compartilhado, login remoto não confiável	Reproduzem o UGS (sessão sobrevive à queda) sem rede real	Testes contra o UGS de verdade (lentos e não determinísticos).  
D108	Quedas programadas em pontos exatos e só nos envios	Testes determinísticos; a leitura que o caso de uso faz antes de gravar não "gasta" a queda	Falhas aleatórias por porcentagem.  
D109	Cenários de ponta a ponta pelos casos de uso, num aparelho montado como o HexaSaveModule	Testa a composição real dos decorators, além da lógica	Só testes unitários do decorator isolado.  
D110	Restart() preserva disco e fila e recria sessão e decorators	Simula fechar e abrir o jogo de forma fiel	Reiniciar recriando tudo (perderia o disco).  
D111	Validar a suíte com teste de mutação manual (5 defeitos plantados)	Mostra que os testes protegem os pontos críticos	Confiar só na contagem de testes verdes.  
D112	FileSyncStateStore testado em pasta temporária real, gravando com uma instância e lendo com outra	Prova a persistência entre execuções	Testar só a versão em memória.  