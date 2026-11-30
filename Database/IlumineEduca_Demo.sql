-- Entrada do sqlcmd para a instância LocalDB exclusiva da demonstração.
SET NOCOUNT ON;

IF DB_NAME() <> N'master' OR ISNULL(CONVERT(int, SERVERPROPERTY('IsLocalDB')), 0) <> 1
    THROW 51100, N'Inicie a configuração em master no SQL Server LocalDB.', 1;

-- A conexão do sqlcmd mantém este bloqueio até sair, inclusive entre os lotes.
DECLARE @bloqueio int;
EXEC @bloqueio = sys.sp_getapplock @Resource = N'IlumineEduca.PrepararDemo',
    @LockMode = 'Exclusive', @LockOwner = 'Session', @LockTimeout = 30000;
IF @bloqueio < 0
    THROW 51101, N'Outra sessão está configurando a demonstração. Tente novamente.', 1;

IF DB_ID(N'IlumineEduca_Demo') IS NULL
BEGIN
    EXEC (N'CREATE DATABASE [IlumineEduca_Demo]');
    EXEC IlumineEduca_Demo.sys.sp_addextendedproperty @name = N'IlumineEduca.Demo', @value = 1;
END;
GO

USE [IlumineEduca_Demo];
GO

IF NOT EXISTS (SELECT 1 FROM sys.extended_properties
    WHERE class = 0 AND name = N'IlumineEduca.Demo' AND TRY_CONVERT(int, value) = 1)
    THROW 51102, N'O banco existente não foi criado por este kit. Nenhuma alteração foi aplicada a ele.', 1;

IF EXISTS (SELECT 1 FROM sys.tables WHERE is_ms_shipped = 0)
BEGIN
    IF (SELECT COUNT(*) FROM sys.tables WHERE schema_id = SCHEMA_ID(N'dbo')
        AND name IN (N'Acessibilidade', N'Atividade', N'Crianca', N'DadosUso',
            N'Disciplina', N'Fase', N'Responsavel', N'TermoDeUso')) <> 8
        THROW 51103, N'O esquema da demonstração está incompleto. Revise o banco antes de continuar.', 1;
    RETURN;
END;

:r Database\IlumineEduca_Schema.sql
GO

:r Database\IlumineEduca_CatalogoMvp.sql
GO
