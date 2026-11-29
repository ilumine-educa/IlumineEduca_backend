-- Esquema das oito tabelas de Ilumine.Educa extraído de IlumineEduca.dacpac.
-- Execute no contexto de um banco de usuário vazio no SQL Server LocalDB.
-- As chaves primárias sem nome no pacote recebem nomes gerados pelo SQL Server.

SET NOCOUNT ON;
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
SET XACT_ABORT ON;

IF ISNULL(CONVERT(int, SERVERPROPERTY('IsLocalDB')), 0) <> 1
    THROW 51000, N'Execute este script em uma instância do SQL Server LocalDB.', 1;

IF DB_NAME() IN (N'master', N'model', N'msdb', N'tempdb')
    OR EXISTS (SELECT 1 FROM sys.tables WHERE is_ms_shipped = 0)
    THROW 51001, N'Selecione um banco de usuário vazio para criar o esquema.', 1;

BEGIN TRY
    BEGIN TRANSACTION;

    CREATE TABLE [dbo].[Acessibilidade] (
        [id] int IDENTITY(1, 1) NOT NULL,
        [fonteAmpliada] bit NOT NULL,
        [darkMode] bit NOT NULL,
        [coresQuentes] bit NOT NULL,
        [audio] bit NOT NULL,
        [dataMudanca] date NOT NULL,
        [criancaId] int NOT NULL,
        PRIMARY KEY CLUSTERED ([id])
    );

    CREATE TABLE [dbo].[Atividade] (
        [id] int IDENTITY(1, 1) NOT NULL,
        [criancaId] int NULL,
        [faseId] int NOT NULL,
        [nome] varchar(255) COLLATE SQL_Latin1_General_CP1_CI_AS NOT NULL,
        [habilidade] varchar(255) COLLATE SQL_Latin1_General_CP1_CI_AS NOT NULL,
        [descricao] varchar(255) COLLATE SQL_Latin1_General_CP1_CI_AS NOT NULL,
        [duracaoMinutos] time(7) NOT NULL,
        [nivelDificuldade] varchar(10) COLLATE SQL_Latin1_General_CP1_CI_AS NOT NULL,
        PRIMARY KEY CLUSTERED ([id])
    );

    CREATE TABLE [dbo].[Crianca] (
        [id] int IDENTITY(1, 1) NOT NULL,
        [nomeCompleto] varchar(255) COLLATE SQL_Latin1_General_CP1_CI_AS NOT NULL,
        [dataNascimento] date NOT NULL,
        [gosto] varchar(255) COLLATE SQL_Latin1_General_CP1_CI_AS NULL,
        [dataCriacaoPerfil] date NOT NULL,
        [tempoIntervalo] time(7) NOT NULL,
        [idade] int NOT NULL,
        [responsavelId] int NOT NULL,
        PRIMARY KEY CLUSTERED ([id])
    );

    CREATE TABLE [dbo].[DadosUso] (
        [id] int IDENTITY(1, 1) NOT NULL,
        [atividadeId] int NOT NULL,
        [nivelJogado] varchar(10) COLLATE SQL_Latin1_General_CP1_CI_AS NOT NULL,
        [quantidadeFasesDesbloqueadas] int NOT NULL,
        [inicioAtividade] datetime NOT NULL,
        [fimAtividade] datetime NOT NULL,
        [pausas] time(7) NOT NULL,
        [tempoUso] time(7) NOT NULL,
        [criancaId] int NULL,
        PRIMARY KEY CLUSTERED ([id])
    );

    CREATE TABLE [dbo].[Disciplina] (
        [id] int IDENTITY(1, 1) NOT NULL,
        [nome] varchar(255) COLLATE SQL_Latin1_General_CP1_CI_AS NOT NULL,
        [descricao] varchar(255) COLLATE SQL_Latin1_General_CP1_CI_AS NOT NULL,
        [quantidadeFases] int NOT NULL,
        PRIMARY KEY CLUSTERED ([id])
    );

    CREATE TABLE [dbo].[Fase] (
        [id] int IDENTITY(1, 1) NOT NULL,
        [disciplinaId] int NOT NULL,
        [nome] varchar(255) COLLATE SQL_Latin1_General_CP1_CI_AS NOT NULL,
        [acertos] int NOT NULL,
        [erros] int NOT NULL,
        PRIMARY KEY CLUSTERED ([id])
    );

    CREATE TABLE [dbo].[Responsavel] (
        [id] int IDENTITY(1, 1) NOT NULL,
        [nome] varchar(255) COLLATE SQL_Latin1_General_CP1_CI_AS NOT NULL,
        [email] varchar(255) COLLATE SQL_Latin1_General_CP1_CI_AS NOT NULL,
        [senha] varchar(255) COLLATE SQL_Latin1_General_CP1_CI_AS NOT NULL,
        [dataCriacao] date NOT NULL,
        PRIMARY KEY CLUSTERED ([id]),
        CONSTRAINT [UQ_Responsavel_email] UNIQUE NONCLUSTERED ([email])
    );

    CREATE TABLE [dbo].[TermoDeUso] (
        [id] int IDENTITY(1, 1) NOT NULL,
        [dataConsentimento] date NOT NULL,
        [validadeConsentimento] date NOT NULL,
        [versaoConsentimento] decimal(5,2) NOT NULL,
        [aceitacaoResponsavel] bit NOT NULL,
        [responsavelId] int NOT NULL,
        PRIMARY KEY CLUSTERED ([id])
    );

    ALTER TABLE [dbo].[Acessibilidade] WITH CHECK
        ADD CONSTRAINT [FK_Crianca_Acessibilidade] FOREIGN KEY ([criancaId])
        REFERENCES [dbo].[Crianca] ([id])
        ON DELETE NO ACTION ON UPDATE NO ACTION;

    ALTER TABLE [dbo].[Atividade] WITH CHECK
        ADD CONSTRAINT [FK_Atividade_Crianca] FOREIGN KEY ([criancaId])
        REFERENCES [dbo].[Crianca] ([id])
        ON DELETE NO ACTION ON UPDATE NO ACTION;

    ALTER TABLE [dbo].[Atividade] WITH CHECK
        ADD CONSTRAINT [FK_Atividade_Fase] FOREIGN KEY ([faseId])
        REFERENCES [dbo].[Fase] ([id])
        ON DELETE NO ACTION ON UPDATE NO ACTION;

    ALTER TABLE [dbo].[Crianca] WITH CHECK
        ADD CONSTRAINT [FK_Responsavel_Crianca] FOREIGN KEY ([responsavelId])
        REFERENCES [dbo].[Responsavel] ([id])
        ON DELETE NO ACTION ON UPDATE NO ACTION;

    ALTER TABLE [dbo].[DadosUso] WITH CHECK
        ADD CONSTRAINT [FK_DadosUso_Atividade] FOREIGN KEY ([atividadeId])
        REFERENCES [dbo].[Atividade] ([id])
        ON DELETE NO ACTION ON UPDATE NO ACTION;

    ALTER TABLE [dbo].[DadosUso] WITH CHECK
        ADD CONSTRAINT [FK_DadosUso_Crianca] FOREIGN KEY ([criancaId])
        REFERENCES [dbo].[Crianca] ([id])
        ON DELETE NO ACTION ON UPDATE NO ACTION;

    ALTER TABLE [dbo].[Fase] WITH CHECK
        ADD CONSTRAINT [FK_Fase_Disciplina] FOREIGN KEY ([disciplinaId])
        REFERENCES [dbo].[Disciplina] ([id])
        ON DELETE NO ACTION ON UPDATE NO ACTION;

    ALTER TABLE [dbo].[TermoDeUso] WITH CHECK
        ADD CONSTRAINT [FK_Responsavel_TermoDeUso] FOREIGN KEY ([responsavelId])
        REFERENCES [dbo].[Responsavel] ([id])
        ON DELETE NO ACTION ON UPDATE NO ACTION;

    COMMIT TRANSACTION;
END TRY
BEGIN CATCH
    IF XACT_STATE() <> 0
        ROLLBACK TRANSACTION;
    THROW;
END CATCH;
