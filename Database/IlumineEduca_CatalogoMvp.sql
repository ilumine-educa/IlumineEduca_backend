-- Execute com sqlcmd e informe BancoEsperado, LocalDB e Aplicar.
SET NOCOUNT ON;
SET XACT_ABORT ON;
SET LOCK_TIMEOUT 10000;
SET TRANSACTION ISOLATION LEVEL SERIALIZABLE;

DECLARE @bancoEsperado nvarchar(128) = N'$(BancoEsperado)';
DECLARE @localDB int = TRY_CONVERT(int, N'$(LocalDB)');
DECLARE @aplicar int = TRY_CONVERT(int, N'$(Aplicar)');

IF @aplicar IS NULL OR @aplicar NOT IN (0, 1) OR @localDB IS NULL OR @localDB NOT IN (0, 1)
    THROW 51000, N'Informe Aplicar e LocalDB como 0 ou 1.', 1;

IF DB_NAME() COLLATE Latin1_General_100_BIN2 <> @bancoEsperado
    OR DB_NAME() IN (N'master', N'model', N'msdb', N'tempdb')
    OR ISNULL(CONVERT(int, SERVERPROPERTY('IsLocalDB')), 0) <> @localDB
    OR (@localDB = 0 AND ISNULL(CONVERT(int, SERVERPROPERTY('EngineEdition')), 0) <> 5)
    OR (@localDB = 1 AND DB_NAME() COLLATE Latin1_General_100_BIN2 NOT IN (N'IlumineEduca_Test', N'IlumineEduca_Integration_Test', N'IlumineEduca_Demo')
        AND NOT (
            DB_NAME() COLLATE Latin1_General_100_BIN2 LIKE N'IlumineEduca[_]Integration[_]Test[_]%'
            AND LEN(DB_NAME()) = LEN(N'IlumineEduca_Integration_Test_') + 32
            AND RIGHT(DB_NAME(), 32) COLLATE Latin1_General_100_BIN2 NOT LIKE N'%[^0-9a-f]%'
        ))
    OR (@localDB = 1 AND DB_NAME() COLLATE Latin1_General_100_BIN2 = N'IlumineEduca_Demo'
        AND NOT EXISTS (SELECT 1 FROM sys.extended_properties
            WHERE class = 0 AND name = N'IlumineEduca.Demo' AND TRY_CONVERT(int, value) = 1))
    THROW 51001, N'O banco ou o tipo de instância não corresponde ao destino autorizado.', 1;

DECLARE @disciplinas TABLE (
    slug varchar(10) PRIMARY KEY,
    nome nvarchar(255) NOT NULL,
    jogo nvarchar(255) NOT NULL,
    habilidade nvarchar(255) NOT NULL,
    descricao nvarchar(255) NOT NULL,
    disciplinaId int NULL
);

DECLARE @fases TABLE (
    slug varchar(10) NOT NULL,
    ordem int NOT NULL,
    nome nvarchar(255) NOT NULL,
    descricao nvarchar(255) NOT NULL,
    faseId int NULL,
    atividadeId int NULL,
    PRIMARY KEY (slug, ordem),
    UNIQUE (slug, nome)
);

-- Fonte: src/lib/trilha/lessons.ts e o componente LessonGame do Ilumine_front.
INSERT INTO @disciplinas (slug, nome, jogo, habilidade, descricao)
VALUES
    ('portugues', N'Português', N'Monte a Palavra', N'Ordenação de sílabas', N'Trilha de formação de palavras a partir de sílabas.'),
    ('matematica', N'Matemática', N'Conte e Descubra', N'Contagem de objetos', N'Trilha de contagem de objetos de 1 a 10.');

INSERT INTO @fases (slug, ordem, nome, descricao)
VALUES
    ('portugues', 1, N'A casa', N'Ordene as sílabas para montar a palavra CASA.'),
    ('portugues', 2, N'A bola', N'Ordene as sílabas para montar a palavra BOLA.'),
    ('portugues', 3, N'O pato', N'Ordene as sílabas para montar a palavra PATO.'),
    ('portugues', 4, N'Três sílabas', N'Ordene as três sílabas para montar a palavra SAPATO.'),
    ('matematica', 1, N'De 1 a 3', N'Conte de 1 a 3 objetos e selecione o total.'),
    ('matematica', 2, N'De 4 a 5', N'Conte de 4 a 5 objetos e selecione o total.'),
    ('matematica', 3, N'De 6 a 8', N'Conte de 6 a 8 objetos e selecione o total.'),
    ('matematica', 4, N'De 9 a 10', N'Conte de 9 a 10 objetos e selecione o total.');

-- O esquema exige valores. Estes marcadores significam que a fonte não informa o campo.
DECLARE @duracaoNaoInformada time(7) = '00:00:00';
DECLARE @dificuldadeNaoInformada varchar(10) = 'N/D';

DECLARE @disciplinasInseridas int = 0, @fasesInseridas int = 0, @atividadesInseridas int = 0;

BEGIN TRY
    BEGIN TRANSACTION;

    DECLARE @resultadoBloqueio int;
    EXEC @resultadoBloqueio = sys.sp_getapplock
        @Resource = N'IlumineEduca.CatalogoMvp',
        @LockMode = 'Exclusive',
        @LockOwner = 'Transaction',
        @LockTimeout = 10000;

    IF @resultadoBloqueio < 0
        THROW 51002, N'Não foi possível obter o bloqueio para conferir o catálogo.', 1;

    -- A comparação tolerante identifica possíveis registros legados antes de aceitar a grafia exata.
    IF EXISTS (
        SELECT fonte.slug
        FROM @disciplinas fonte
        JOIN dbo.Disciplina existente
            ON TRIM(existente.nome) COLLATE Latin1_General_100_CI_AI = fonte.nome
        GROUP BY fonte.slug
        HAVING COUNT(*) > 1
    )
        THROW 51003, N'Há disciplinas duplicadas para um nome do catálogo.', 1;

    UPDATE fonte SET disciplinaId = existente.id
    FROM @disciplinas fonte
    JOIN dbo.Disciplina existente
        ON TRIM(existente.nome) COLLATE Latin1_General_100_CI_AI = fonte.nome;

    IF EXISTS (
        SELECT 1
        FROM @disciplinas fonte
        JOIN dbo.Disciplina existente ON existente.id = fonte.disciplinaId
        WHERE existente.nome COLLATE Latin1_General_100_BIN2 <> fonte.nome
           OR existente.quantidadeFases <> (SELECT COUNT(*) FROM @fases f WHERE f.slug = fonte.slug)
    )
        THROW 51004, N'A grafia ou a quantidade de fases de uma disciplina existente diverge do catálogo.', 1;

    IF EXISTS (
        SELECT fonte.slug, fonte.ordem
        FROM @fases fonte
        JOIN @disciplinas d ON d.slug = fonte.slug
        JOIN dbo.Fase existente ON existente.disciplinaId = d.disciplinaId
            AND TRIM(existente.nome) COLLATE Latin1_General_100_CI_AI = fonte.nome
        GROUP BY fonte.slug, fonte.ordem
        HAVING COUNT(*) > 1
    )
        THROW 51005, N'Há fases duplicadas para um nome do catálogo na mesma disciplina.', 1;

    UPDATE fonte SET faseId = existente.id
    FROM @fases fonte
    JOIN @disciplinas d ON d.slug = fonte.slug
    JOIN dbo.Fase existente ON existente.disciplinaId = d.disciplinaId
        AND TRIM(existente.nome) COLLATE Latin1_General_100_CI_AI = fonte.nome;

    IF EXISTS (
        SELECT 1
        FROM @disciplinas d
        JOIN dbo.Fase existente ON existente.disciplinaId = d.disciplinaId
        LEFT JOIN @fases fonte ON fonte.faseId = existente.id
        WHERE fonte.faseId IS NULL OR existente.nome COLLATE Latin1_General_100_BIN2 <> fonte.nome
    )
        THROW 51006, N'Uma disciplina do catálogo tem uma fase extra ou com grafia divergente.', 1;

    -- Um jogo conhecido fora da própria trilha pode ter histórico em um ID legado.
    IF EXISTS (
        SELECT 1
        FROM dbo.Atividade a
        JOIN @disciplinas d ON TRIM(a.nome) COLLATE Latin1_General_100_CI_AI = d.jogo
        LEFT JOIN @fases f ON f.faseId = a.faseId AND f.slug = d.slug
        WHERE a.criancaId IS NULL AND f.faseId IS NULL
    )
        THROW 51009, N'Uma atividade do catálogo está vinculada a uma fase fora da trilha correspondente.', 1;

    -- Os vínculos de uso referenciam a atividade pelo ID. Reutilize a atividade geral existente.
    IF EXISTS (
        SELECT a.faseId
        FROM @fases fonte
        JOIN dbo.Atividade a ON a.faseId = fonte.faseId AND a.criancaId IS NULL
        GROUP BY a.faseId
        HAVING COUNT(*) > 1
    ) OR EXISTS (
        SELECT 1
        FROM @fases fonte
        JOIN @disciplinas d ON d.slug = fonte.slug
        JOIN dbo.Atividade a ON a.faseId = fonte.faseId AND a.criancaId IS NULL
        WHERE a.nome COLLATE Latin1_General_100_BIN2 <> d.jogo
    )
        THROW 51007, N'Uma fase do catálogo tem atividades gerais duplicadas ou com nome divergente.', 1;

    UPDATE fonte SET atividadeId = a.id
    FROM @fases fonte
    JOIN dbo.Atividade a ON a.faseId = fonte.faseId AND a.criancaId IS NULL;

    DECLARE @disciplinasPendentes int = (SELECT COUNT(*) FROM @disciplinas WHERE disciplinaId IS NULL);
    DECLARE @fasesPendentes int = (SELECT COUNT(*) FROM @fases WHERE faseId IS NULL);
    DECLARE @atividadesPendentes int = (SELECT COUNT(*) FROM @fases WHERE atividadeId IS NULL);

    IF @aplicar = 1
    BEGIN
        INSERT INTO dbo.Disciplina (nome, descricao, quantidadeFases)
        SELECT d.nome, d.descricao, (SELECT COUNT(*) FROM @fases f WHERE f.slug = d.slug)
        FROM @disciplinas d
        WHERE d.disciplinaId IS NULL;
        SET @disciplinasInseridas = @@ROWCOUNT;

        UPDATE fonte SET disciplinaId = d.id
        FROM @disciplinas fonte
        JOIN dbo.Disciplina d ON d.nome COLLATE Latin1_General_100_BIN2 = fonte.nome
        WHERE fonte.disciplinaId IS NULL;

        INSERT INTO dbo.Fase (disciplinaId, nome, acertos, erros)
        SELECT d.disciplinaId, f.nome, 0, 0
        FROM @fases f
        JOIN @disciplinas d ON d.slug = f.slug
        WHERE f.faseId IS NULL
        ORDER BY d.disciplinaId, f.ordem;
        SET @fasesInseridas = @@ROWCOUNT;

        UPDATE fonte SET faseId = f.id
        FROM @fases fonte
        JOIN @disciplinas d ON d.slug = fonte.slug
        JOIN dbo.Fase f ON f.disciplinaId = d.disciplinaId
            AND f.nome COLLATE Latin1_General_100_BIN2 = fonte.nome
        WHERE fonte.faseId IS NULL;

        INSERT INTO dbo.Atividade (criancaId, faseId, nome, habilidade, descricao, duracaoMinutos, nivelDificuldade)
        SELECT NULL, f.faseId, d.jogo, d.habilidade, f.descricao, @duracaoNaoInformada, @dificuldadeNaoInformada
        FROM @fases f
        JOIN @disciplinas d ON d.slug = f.slug
        WHERE f.atividadeId IS NULL
        ORDER BY d.disciplinaId, f.ordem;
        SET @atividadesInseridas = @@ROWCOUNT;

        UPDATE fonte SET atividadeId = a.id
        FROM @fases fonte
        JOIN @disciplinas d ON d.slug = fonte.slug
        JOIN dbo.Atividade a ON a.faseId = fonte.faseId AND a.criancaId IS NULL
            AND a.nome COLLATE Latin1_General_100_BIN2 = d.jogo
        WHERE fonte.atividadeId IS NULL;

        IF EXISTS (SELECT 1 FROM @fases WHERE faseId IS NULL OR atividadeId IS NULL)
            THROW 51008, N'O catálogo gravado não pôde ser conferido.', 1;
    END;

    SELECT f.slug, f.ordem, d.nome AS disciplina, f.nome AS fase, d.jogo AS jogo,
        d.disciplinaId, f.faseId, f.atividadeId,
        COALESCE(dd.descricao, d.descricao) AS descricaoDisciplina,
        COALESCE(a.habilidade, d.habilidade) AS habilidade,
        COALESCE(a.descricao, f.descricao) AS descricaoAtividade,
        COALESCE(a.duracaoMinutos, @duracaoNaoInformada) AS duracaoMinutos,
        COALESCE(a.nivelDificuldade, @dificuldadeNaoInformada) AS nivelDificuldade
    INTO #mapaCatalogoMvp
    FROM @fases f
    JOIN @disciplinas d ON d.slug = f.slug
    LEFT JOIN dbo.Disciplina dd ON dd.id = d.disciplinaId
    LEFT JOIN dbo.Atividade a ON a.id = f.atividadeId;

    COMMIT TRANSACTION;

    SELECT DB_NAME() AS banco, @aplicar AS aplicado,
        @disciplinasPendentes AS disciplinasPendentes, @fasesPendentes AS fasesPendentes,
        @atividadesPendentes AS atividadesPendentes, @disciplinasInseridas AS disciplinasInseridas,
        @fasesInseridas AS fasesInseridas, @atividadesInseridas AS atividadesInseridas;

    SELECT * FROM #mapaCatalogoMvp ORDER BY slug, ordem;
    DROP TABLE #mapaCatalogoMvp;
END TRY
BEGIN CATCH
    IF XACT_STATE() <> 0
        ROLLBACK TRANSACTION;
    THROW;
END CATCH;
