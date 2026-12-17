using System.Buffers.Binary;

namespace HRKnowledgeBase.Services.Retrieval;

public static class VectorMath
{
    public static byte[] SerializeEmbedding(float[] embedding)
    {
        ArgumentNullException.ThrowIfNull(embedding);
        if (embedding.Length == 0)
            throw new ArgumentException("Embedding cannot be empty.", nameof(embedding));

        var bytes = new byte[embedding.Length * sizeof(float)];
        for (int i = 0; i < embedding.Length; i++)
        {
            if (!float.IsFinite(embedding[i]))
                throw new ArgumentException("Embedding contains a non-finite value.", nameof(embedding));

            BinaryPrimitives.WriteInt32LittleEndian(
                bytes.AsSpan(i * sizeof(float), sizeof(float)),
                BitConverter.SingleToInt32Bits(embedding[i]));
        }

        return bytes;
    }

    public static float[] DeserializeEmbedding(byte[] bytes)
    {
        ArgumentNullException.ThrowIfNull(bytes);
        if (bytes.Length == 0 || bytes.Length % sizeof(float) != 0)
            throw new InvalidOperationException("Stored embedding has an invalid byte length.");

        var embedding = new float[bytes.Length / sizeof(float)];
        for (int i = 0; i < embedding.Length; i++)
        {
            int raw = BinaryPrimitives.ReadInt32LittleEndian(
                bytes.AsSpan(i * sizeof(float), sizeof(float)));
            embedding[i] = BitConverter.Int32BitsToSingle(raw);
        }

        return embedding;
    }

    public static float CosineSimilarity(ReadOnlySpan<float> left, ReadOnlySpan<float> right)
    {
        if (left.Length != right.Length)
            throw new InvalidOperationException(
                $"Embedding dimension mismatch: {left.Length} vs {right.Length}.");

        double dotProduct = 0;
        double leftMagSq = 0;
        double rightMagSq = 0;

        for (int i = 0; i < left.Length; i++)
        {
            dotProduct += left[i] * right[i];
            leftMagSq += left[i] * left[i];
            rightMagSq += right[i] * right[i];
        }

        if (leftMagSq == 0 || rightMagSq == 0)
            return 0f;

        return (float)(dotProduct / Math.Sqrt(leftMagSq * rightMagSq));
    }
}
