using Npgsql;
using Pgvector;
using Triage.Core.Data;
using Triage.Core.Domain;

namespace Triage.ClinicalMcp.Guidelines;

/// <summary>Finds guidelines by meaning, using section vectors stored in Postgres.</summary>
public sealed class GuidelineIndex(
    NpgsqlDataSource database,
    TextEmbedder embedder,
    SyntheticData data
)
{
    /// <summary>
    /// Matches are made on sections, but whole guidelines are returned: one section on its own could hide the
    /// emergency criteria next to it.
    /// </summary>
    private const int MaxGuidelines = 2;

    /// <summary>Rebuilds the index at startup, so it always matches the guideline files.</summary>
    public async Task BuildAsync(CancellationToken cancellationToken)
    {
        await using var connection = await database.OpenConnectionAsync(cancellationToken);
        await using (var transaction = await connection.BeginTransactionAsync(cancellationToken))
        {
            await using var setup = new NpgsqlCommand(
                $"""
                -- Two copies of this service may start together. The number is arbitrary.
                SELECT pg_advisory_xact_lock(7419);
                CREATE EXTENSION IF NOT EXISTS vector;
                CREATE SCHEMA IF NOT EXISTS guidelines;
                CREATE TABLE IF NOT EXISTS guidelines.sections (
                    guideline_id text NOT NULL,
                    position integer NOT NULL,
                    embedding vector({TextEmbedder.Dimensions}) NOT NULL,
                    PRIMARY KEY (guideline_id, position)
                );
                """,
                connection,
                transaction
            );
            await setup.ExecuteNonQueryAsync(cancellationToken);
            // The connection does not know the vector type until the extension exists.
            await connection.ReloadTypesAsync(cancellationToken);

            await using var batch = new NpgsqlBatch(connection, transaction);
            batch.BatchCommands.Add(new NpgsqlBatchCommand("DELETE FROM guidelines.sections"));
            foreach (var section in data.Guidelines.Values.SelectMany(GuidelineSection.Split))
            {
                batch.BatchCommands.Add(
                    new NpgsqlBatchCommand(
                        "INSERT INTO guidelines.sections (guideline_id, position, embedding) VALUES ($1, $2, $3)"
                    )
                    {
                        Parameters =
                        {
                            new() { Value = section.GuidelineId },
                            new() { Value = section.Position },
                            new() { Value = new Vector(embedder.EmbedPassage(section.Text)) },
                        },
                    }
                );
            }

            await batch.ExecuteNonQueryAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
    }

    /// <returns>The closest guidelines, best first.</returns>
    public async Task<IReadOnlyList<Guideline>> SearchAsync(
        string query,
        CancellationToken cancellationToken
    )
    {
        // No vector index: comparing every row is exact, and fast at this size.
        await using var command = database.CreateCommand(
            """
            SELECT guideline_id
            FROM guidelines.sections
            GROUP BY guideline_id
            ORDER BY min(embedding <=> $1)
            LIMIT $2
            """
        );
        command.Parameters.Add(new() { Value = new Vector(embedder.EmbedQuery(query)) });
        command.Parameters.Add(new() { Value = MaxGuidelines });

        var found = new List<Guideline>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            found.Add(data.Guidelines[reader.GetString(0)]);
        }

        return found;
    }
}
