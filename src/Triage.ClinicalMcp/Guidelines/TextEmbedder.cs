using System.Numerics.Tensors;
using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.Tokenizers;

namespace Triage.ClinicalMcp.Guidelines;

/// <summary>
/// Turns text into a vector so that texts with similar meaning are close together. Runs bge-small-en-v1.5
/// inside this process, so no text leaves the machine.
/// </summary>
public sealed class TextEmbedder : IDisposable
{
    public const int Dimensions = 384;

    private const int MaxTokens = 512;

    /// <summary>The model's authors recommend this in front of a search query, but not in front of passages.</summary>
    private const string QueryInstruction =
        "Represent this sentence for searching relevant passages: ";

    private readonly InferenceSession _session;
    private readonly BertTokenizer _tokenizer;

    public TextEmbedder(string modelDirectory)
    {
        var model = Path.Combine(modelDirectory, "model.onnx");
        if (!File.Exists(model))
        {
            throw new FileNotFoundException(
                $"The embedding model is not in {modelDirectory}. Run scripts/get-embedding-model.sh first."
            );
        }

        _session = new InferenceSession(model);
        _tokenizer = BertTokenizer.Create(Path.Combine(modelDirectory, "vocab.txt"));
    }

    public float[] EmbedQuery(string query) => EmbedPassage(QueryInstruction + query);

    public float[] EmbedPassage(string text)
    {
        var ids = _tokenizer
            .EncodeToIds(text, MaxTokens, addSpecialTokens: true, out _, out _)
            .Select(id => (long)id)
            .ToArray();
        long[] shape = [1, ids.Length];

        using var input = OrtValue.CreateTensorValueFromMemory(ids, shape);
        using var mask = OrtValue.CreateTensorValueFromMemory(
            Enumerable.Repeat(1L, ids.Length).ToArray(),
            shape
        );
        using var types = OrtValue.CreateTensorValueFromMemory(new long[ids.Length], shape);
        using var options = new RunOptions();
        using var outputs = _session.Run(
            options,
            new Dictionary<string, OrtValue>
            {
                ["input_ids"] = input,
                ["attention_mask"] = mask,
                ["token_type_ids"] = types,
            },
            _session.OutputNames
        );

        // The first token stands for the whole text, scaled to length 1.
        var vector = outputs[0].GetTensorDataAsSpan<float>()[..Dimensions].ToArray();
        TensorPrimitives.Divide(vector, TensorPrimitives.Norm(vector), vector);
        return vector;
    }

    public void Dispose() => _session.Dispose();
}
