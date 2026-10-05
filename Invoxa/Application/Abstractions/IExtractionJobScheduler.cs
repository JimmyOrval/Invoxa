namespace Application.Abstractions;

public interface IExtractionJobScheduler
{
    void Enqueue(Guid documentId);
}