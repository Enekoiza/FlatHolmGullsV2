namespace Application.Abstractions;

/// <summary>A command that imports an uploaded file; AuditBehaviour also records when it fails.</summary>
public interface IImportCommand
{
    string FileName { get; }
}
