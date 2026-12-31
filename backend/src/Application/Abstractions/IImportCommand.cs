namespace Application.Abstractions;

/// <summary>A command that imports an uploaded file; AuditBehaviour also records when it fails.</summary>
public interface IImportCommand
{
    string FileName { get; }

    /// <summary>True when rows can already be saved by the time a later step fails.</summary>
    bool MayFailAfterSaving => false;
}
