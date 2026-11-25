using System;
using System.Collections.Generic;
using IlumineEduca_backend.Models;
using Microsoft.EntityFrameworkCore;

namespace IlumineEduca_backend.Data;

public partial class IlumineEducaContext : DbContext
{
    public IlumineEducaContext(DbContextOptions<IlumineEducaContext> options)
        : base(options)
    {
    }

    public virtual DbSet<Acessibilidade> Acessibilidades { get; set; }

    public virtual DbSet<Atividade> Atividades { get; set; }

    public virtual DbSet<Crianca> Criancas { get; set; }

    public virtual DbSet<DadosUso> DadosUsos { get; set; }

    public virtual DbSet<Disciplina> Disciplinas { get; set; }

    public virtual DbSet<Fase> Fases { get; set; }

    public virtual DbSet<Responsavel> Responsavels { get; set; }

    public virtual DbSet<TermoDeUso> TermoDeUsos { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Acessibilidade>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK__Acessibi__3213E83F7995C8E3");

            entity.ToTable("Acessibilidade");

            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.Audio).HasColumnName("audio");
            entity.Property(e => e.CoresQuentes).HasColumnName("coresQuentes");
            entity.Property(e => e.CriancaId).HasColumnName("criancaId");
            entity.Property(e => e.DarkMode).HasColumnName("darkMode");
            entity.Property(e => e.DataMudanca).HasColumnName("dataMudanca");
            entity.Property(e => e.FonteAmpliada).HasColumnName("fonteAmpliada");

            entity.HasOne(d => d.Crianca).WithMany(p => p.Acessibilidades)
                .HasForeignKey(d => d.CriancaId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Crianca_Acessibilidade");
        });

        modelBuilder.Entity<Atividade>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK__Atividad__3213E83F5626BC11");

            entity.ToTable("Atividade");

            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.CriancaId).HasColumnName("criancaId");
            entity.Property(e => e.Descricao)
                .HasMaxLength(255)
                .IsUnicode(false)
                .HasColumnName("descricao");
            entity.Property(e => e.DuracaoMinutos).HasColumnName("duracaoMinutos");
            entity.Property(e => e.FaseId).HasColumnName("faseId");
            entity.Property(e => e.Habilidade)
                .HasMaxLength(255)
                .IsUnicode(false)
                .HasColumnName("habilidade");
            entity.Property(e => e.NivelDificuldade)
                .HasMaxLength(10)
                .IsUnicode(false)
                .HasColumnName("nivelDificuldade");
            entity.Property(e => e.Nome)
                .HasMaxLength(255)
                .IsUnicode(false)
                .HasColumnName("nome");

            entity.HasOne(d => d.Crianca).WithMany(p => p.Atividades)
                .HasForeignKey(d => d.CriancaId)
                .HasConstraintName("FK_Atividade_Crianca");

            entity.HasOne(d => d.Fase).WithMany(p => p.Atividades)
                .HasForeignKey(d => d.FaseId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Atividade_Fase");
        });

        modelBuilder.Entity<Crianca>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK__Crianca__3213E83F823A2845");

            entity.ToTable("Crianca");

            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.DataCriacaoPerfil).HasColumnName("dataCriacaoPerfil");
            entity.Property(e => e.DataNascimento).HasColumnName("dataNascimento");
            entity.Property(e => e.Gosto)
                .HasMaxLength(255)
                .IsUnicode(false)
                .HasColumnName("gosto");
            entity.Property(e => e.Idade).HasColumnName("idade");
            entity.Property(e => e.NomeCompleto)
                .HasMaxLength(255)
                .IsUnicode(false)
                .HasColumnName("nomeCompleto");
            entity.Property(e => e.ResponsavelId).HasColumnName("responsavelId");
            entity.Property(e => e.TempoIntervalo).HasColumnName("tempoIntervalo");

            entity.HasOne(d => d.Responsavel).WithMany(p => p.Criancas)
                .HasForeignKey(d => d.ResponsavelId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Responsavel_Crianca");
        });

        modelBuilder.Entity<DadosUso>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK__DadosUso__3213E83FE1F78A43");

            entity.ToTable("DadosUso");

            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.AtividadeId).HasColumnName("atividadeId");
            entity.Property(e => e.CriancaId).HasColumnName("criancaId");
            entity.Property(e => e.FimAtividade)
                .HasColumnType("datetime")
                .HasColumnName("fimAtividade");
            entity.Property(e => e.InicioAtividade)
                .HasColumnType("datetime")
                .HasColumnName("inicioAtividade");
            entity.Property(e => e.NivelJogado)
                .HasMaxLength(10)
                .IsUnicode(false)
                .HasColumnName("nivelJogado");
            entity.Property(e => e.Pausas).HasColumnName("pausas");
            entity.Property(e => e.QuantidadeFasesDesbloqueadas).HasColumnName("quantidadeFasesDesbloqueadas");
            entity.Property(e => e.TempoUso).HasColumnName("tempoUso");

            entity.HasOne(d => d.Atividade).WithMany(p => p.DadosUsos)
                .HasForeignKey(d => d.AtividadeId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_DadosUso_Atividade");

            entity.HasOne(d => d.Crianca).WithMany(p => p.DadosUsos)
                .HasForeignKey(d => d.CriancaId)
                .HasConstraintName("FK_DadosUso_Crianca");
        });

        modelBuilder.Entity<Disciplina>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK__Discipli__3213E83F91C98EA5");

            entity.ToTable("Disciplina");

            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.Descricao)
                .HasMaxLength(255)
                .IsUnicode(false)
                .HasColumnName("descricao");
            entity.Property(e => e.Nome)
                .HasMaxLength(255)
                .IsUnicode(false)
                .HasColumnName("nome");
            entity.Property(e => e.QuantidadeFases).HasColumnName("quantidadeFases");
        });

        modelBuilder.Entity<Fase>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK__Fase__3213E83FCED58445");

            entity.ToTable("Fase");

            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.Acertos).HasColumnName("acertos");
            entity.Property(e => e.DisciplinaId).HasColumnName("disciplinaId");
            entity.Property(e => e.Erros).HasColumnName("erros");
            entity.Property(e => e.Nome)
                .HasMaxLength(255)
                .IsUnicode(false)
                .HasColumnName("nome");

            entity.HasOne(d => d.Disciplina).WithMany(p => p.Fases)
                .HasForeignKey(d => d.DisciplinaId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Fase_Disciplina");
        });

        modelBuilder.Entity<Responsavel>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK__Responsa__3213E83F87EE72BE");

            entity.ToTable("Responsavel");

            entity.HasIndex(e => e.Email, "UQ_Responsavel_email").IsUnique();

            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.DataCriacao).HasColumnName("dataCriacao");
            entity.Property(e => e.Email)
                .HasMaxLength(255)
                .IsUnicode(false)
                .HasColumnName("email");
            entity.Property(e => e.Nome)
                .HasMaxLength(255)
                .IsUnicode(false)
                .HasColumnName("nome");
            entity.Property(e => e.Senha)
                .HasMaxLength(255)
                .IsUnicode(false)
                .HasColumnName("senha");
        });

        modelBuilder.Entity<TermoDeUso>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK__TermoDeU__3213E83F676C25EB");

            entity.ToTable("TermoDeUso");

            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.AceitacaoResponsavel).HasColumnName("aceitacaoResponsavel");
            entity.Property(e => e.DataConsentimento).HasColumnName("dataConsentimento");
            entity.Property(e => e.ResponsavelId).HasColumnName("responsavelId");
            entity.Property(e => e.ValidadeConsentimento).HasColumnName("validadeConsentimento");
            entity.Property(e => e.VersaoConsentimento)
                .HasColumnType("decimal(5, 2)")
                .HasColumnName("versaoConsentimento");

            entity.HasOne(d => d.Responsavel).WithMany(p => p.TermoDeUsos)
                .HasForeignKey(d => d.ResponsavelId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Responsavel_TermoDeUso");
        });

        OnModelCreatingPartial(modelBuilder);
    }

    partial void OnModelCreatingPartial(ModelBuilder modelBuilder);
}
