SET NOCOUNT ON;
SET XACT_ABORT ON;
IF DB_NAME() <> @bancoTeste OR ISNULL(CONVERT(int, SERVERPROPERTY('IsLocalDB')), 0) <> 1
    THROW 51012, N'Destino de teste incorreto.', 1;

BEGIN TRANSACTION;
IF NOT EXISTS (SELECT 1 FROM dbo.Responsavel WHERE email = 'responsavel.recomendacao.1@example.invalid')
BEGIN
    IF EXISTS (SELECT 1 FROM dbo.Responsavel) OR EXISTS (SELECT 1 FROM dbo.Disciplina)
        THROW 51013, N'O banco deve estar vazio ou conter as fixtures deste teste.', 1;

    DECLARE @hoje date = CONVERT(date, SYSUTCDATETIME());
    DECLARE @adulto int, @outroAdulto int, @semHistorico int, @historicoMat int, @historicoPort int, @outraCrianca int;
    DECLARE @mat int, @port int, @vazia int, @faseMat int, @fasePort int, @bloqueada int, @faseVazia int;
    DECLARE @contagem int, @silabas int;

    INSERT dbo.Responsavel (nome, email, senha, dataCriacao)
        VALUES ('Marcador-responsavel-ficticio', 'responsavel.recomendacao.1@example.invalid', 'senha fixture', @hoje);
    SET @adulto = SCOPE_IDENTITY();
    INSERT dbo.Responsavel (nome, email, senha, dataCriacao)
        VALUES ('Outro responsavel ficticio', 'responsavel.recomendacao.2@example.invalid', 'senha fixture', @hoje);
    SET @outroAdulto = SCOPE_IDENTITY();

    INSERT dbo.Crianca (nomeCompleto, dataNascimento, gosto, dataCriacaoPerfil, tempoIntervalo, idade, responsavelId)
        VALUES ('Marcador-crianca-ficticia', DATEADD(YEAR, -8, @hoje), 'Marcador-gosto-ficticio', @hoje, '00:05', 8, @adulto);
    SET @semHistorico = SCOPE_IDENTITY();
    INSERT dbo.Crianca (nomeCompleto, dataNascimento, dataCriacaoPerfil, tempoIntervalo, idade, responsavelId)
        VALUES ('Perfil ficcao matematica', DATEADD(YEAR, -6, @hoje), @hoje, '00:05', 6, @adulto);
    SET @historicoMat = SCOPE_IDENTITY();
    UPDATE dbo.Crianca SET gosto = 'espaco' WHERE id = @historicoMat;
    INSERT dbo.Acessibilidade (fonteAmpliada, darkMode, coresQuentes, audio, dataMudanca, criancaId)
        VALUES (1, 0, 0, 1, @hoje, @historicoMat);
    INSERT dbo.Crianca (nomeCompleto, dataNascimento, dataCriacaoPerfil, tempoIntervalo, idade, responsavelId)
        VALUES ('Perfil ficcao portugues', DATEADD(YEAR, -12, @hoje), @hoje, '00:05', 12, @adulto);
    SET @historicoPort = SCOPE_IDENTITY();
    INSERT dbo.Crianca (nomeCompleto, dataNascimento, dataCriacaoPerfil, tempoIntervalo, idade, responsavelId)
        VALUES ('Perfil ficcao outra conta', DATEADD(YEAR, -9, @hoje), @hoje, '00:05', 9, @outroAdulto);
    SET @outraCrianca = SCOPE_IDENTITY();
    INSERT dbo.Crianca (nomeCompleto, dataNascimento, dataCriacaoPerfil, tempoIntervalo, idade, responsavelId)
        VALUES ('Perfil ficcao adolescente', DATEADD(YEAR, -14, @hoje), @hoje, '00:05', 14, @adulto);

    INSERT dbo.Disciplina (nome, descricao, quantidadeFases) VALUES ('Matematica ficticia', 'Marcador-descricao-mat', 2);
    SET @mat = SCOPE_IDENTITY();
    INSERT dbo.Disciplina (nome, descricao, quantidadeFases) VALUES ('Portugues ficticio', 'Marcador-descricao-port', 1);
    SET @port = SCOPE_IDENTITY();
    INSERT dbo.Disciplina (nome, descricao, quantidadeFases) VALUES ('Disciplina vazia', 'Sem jogos', 1);
    SET @vazia = SCOPE_IDENTITY();

    INSERT dbo.Fase (disciplinaId, nome, acertos, erros) VALUES (@mat, 'Marcador-fase-mat', 0, 0);
    SET @faseMat = SCOPE_IDENTITY();
    INSERT dbo.Fase (disciplinaId, nome, acertos, erros) VALUES (@mat, 'Fase bloqueada', 0, 0);
    SET @bloqueada = SCOPE_IDENTITY();
    INSERT dbo.Fase (disciplinaId, nome, acertos, erros) VALUES (@port, 'Marcador-fase-port', 0, 0);
    SET @fasePort = SCOPE_IDENTITY();
    INSERT dbo.Fase (disciplinaId, nome, acertos, erros) VALUES (@vazia, 'Fase vazia', 0, 0);
    SET @faseVazia = SCOPE_IDENTITY();

    INSERT dbo.Atividade (criancaId, faseId, nome, habilidade, descricao, duracaoMinutos, nivelDificuldade)
        VALUES (NULL, @faseMat, 'Marcador-atividade-contagem', 'Marcador-habilidade', 'Marcador-descricao', '00:00', 'N/D');
    SET @contagem = SCOPE_IDENTITY();
    INSERT dbo.Atividade (criancaId, faseId, nome, habilidade, descricao, duracaoMinutos, nivelDificuldade)
        VALUES (NULL, @fasePort, 'Marcador-atividade-silabas', 'Marcador-habilidade', 'Marcador-descricao', '00:05', 'NivelReal');
    SET @silabas = SCOPE_IDENTITY();
    INSERT dbo.Atividade (criancaId, faseId, nome, habilidade, descricao, duracaoMinutos, nivelDificuldade)
        VALUES (NULL, @bloqueada, 'Marcador-atividade-bloqueada', 'Marcador-habilidade', 'Marcador-descricao', '00:05', 'NivelReal'),
            (@outraCrianca, @faseMat, 'Marcador-atividade-outra', 'Marcador-habilidade', 'Marcador-descricao', '00:05', 'NivelReal'),
            (@semHistorico, @faseMat, 'Marcador-atividade-propria', 'Marcador-habilidade', 'Marcador-descricao', '00:05', 'NivelReal');

    DECLARE @agora datetime = GETUTCDATE();
    INSERT dbo.DadosUso (criancaId, atividadeId, nivelJogado, quantidadeFasesDesbloqueadas, inicioAtividade, fimAtividade, pausas, tempoUso)
        VALUES (@historicoMat, @contagem, 'Marcador', 99, DATEADD(MINUTE, -20, @agora), DATEADD(MINUTE, -15, @agora), '00:00', '00:05'),
            (@historicoMat, @contagem, 'Marcador', 99, DATEADD(MINUTE, -15, @agora), DATEADD(MINUTE, -10, @agora), '00:00', '00:05'),
            (@historicoPort, @silabas, 'Marcador', 1, DATEADD(MINUTE, -10, @agora), DATEADD(MINUTE, -5, @agora), '00:00', '00:05'),
            (@semHistorico, @contagem, 'Marcador', 99, DATEADD(YEAR, 1, @agora), DATEADD(MINUTE, 5, DATEADD(YEAR, 1, @agora)), '00:00', '00:05'),
            (@semHistorico, @contagem, 'Marcador', 99, DATEADD(MINUTE, -20, @agora), DATEADD(MINUTE, -25, @agora), '00:00', '00:05');
END;
COMMIT TRANSACTION;

SELECT 'adulto', id FROM dbo.Responsavel WHERE email = 'responsavel.recomendacao.1@example.invalid'
UNION ALL SELECT 'outroAdulto', id FROM dbo.Responsavel WHERE email = 'responsavel.recomendacao.2@example.invalid'
UNION ALL SELECT 'semHistorico', id FROM dbo.Crianca WHERE nomeCompleto = 'Marcador-crianca-ficticia'
UNION ALL SELECT 'historicoMat', id FROM dbo.Crianca WHERE nomeCompleto = 'Perfil ficcao matematica'
UNION ALL SELECT 'historicoPort', id FROM dbo.Crianca WHERE nomeCompleto = 'Perfil ficcao portugues'
UNION ALL SELECT 'outraCrianca', id FROM dbo.Crianca WHERE nomeCompleto = 'Perfil ficcao outra conta'
UNION ALL SELECT 'adolescente', id FROM dbo.Crianca WHERE nomeCompleto = 'Perfil ficcao adolescente'
UNION ALL SELECT 'mat', id FROM dbo.Disciplina WHERE nome = 'Matematica ficticia'
UNION ALL SELECT 'port', id FROM dbo.Disciplina WHERE nome = 'Portugues ficticio'
UNION ALL SELECT 'vazia', id FROM dbo.Disciplina WHERE nome = 'Disciplina vazia'
UNION ALL SELECT 'faseMat', id FROM dbo.Fase WHERE nome = 'Marcador-fase-mat'
UNION ALL SELECT 'contagem', id FROM dbo.Atividade WHERE nome = 'Marcador-atividade-contagem'
UNION ALL SELECT 'silabas', id FROM dbo.Atividade WHERE nome = 'Marcador-atividade-silabas'
UNION ALL SELECT 'bloqueada', id FROM dbo.Atividade WHERE nome = 'Marcador-atividade-bloqueada'
UNION ALL SELECT 'privada', id FROM dbo.Atividade WHERE nome = 'Marcador-atividade-outra'
UNION ALL SELECT 'propria', id FROM dbo.Atividade WHERE nome = 'Marcador-atividade-propria';
