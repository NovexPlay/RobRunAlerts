namespace RobRunAlertRelay.Services.Parser;

public interface IEventParser
{
    /// <summary>
    /// Attempts to classify OCR text as an alarm event.
    /// Returns null if the text contains nothing alarm-related.
    /// Never returns a confidently wrong classification — unknown patterns
    /// produce Unclassified rather than a guessed type.
    /// </summary>
    ParsedEvent? Parse(string ocrText);
}
