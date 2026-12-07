using Microsoft.EntityFrameworkCore;
namespace PulseForms.Api;

public sealed class ResultCount { public string QuestionId { get; set; } = ""; public int Count { get; set; } public double? Average { get; set; } }
public sealed class ResultValue { public string QuestionId { get; set; } = ""; public string Value { get; set; } = ""; public int Count { get; set; } }
public sealed class ResultFile { public Guid Id { get; set; } public string Name { get; set; } = ""; public string QuestionId { get; set; } = ""; public int Total { get; set; } }
public sealed class ResultsStore(ApiDb db)
{
    public Task<List<ResultCount>> Counts(Guid id, CancellationToken ct) => db.Database.SqlQuery<ResultCount>($"""
        SELECT a->>'QuestionId' AS "QuestionId", COUNT(*)::int AS "Count",
        AVG(CASE WHEN a->>'Text' ~ '^[0-9]?[0-9]$' THEN (a->>'Text')::double precision END) AS "Average"
        FROM api."Submissions" s CROSS JOIN LATERAL jsonb_array_elements(s."AnswersJson"::jsonb) a
        WHERE s."SurveyId"={id} AND (jsonb_array_length(a->'ChoiceIds')>0 OR length(trim(a->>'Text'))>0 OR a->>'FileId' IS NOT NULL)
        GROUP BY a->>'QuestionId'
        """).ToListAsync(ct);
    public Task<List<ResultValue>> Choices(Guid id, CancellationToken ct) => db.Database.SqlQuery<ResultValue>($"""
        SELECT a->>'QuestionId' AS "QuestionId", c AS "Value",COUNT(*)::int AS "Count"
        FROM api."Submissions" s CROSS JOIN LATERAL jsonb_array_elements(s."AnswersJson"::jsonb) a
        CROSS JOIN LATERAL jsonb_array_elements_text(a->'ChoiceIds') c
        WHERE s."SurveyId"={id} GROUP BY a->>'QuestionId',c
        """).ToListAsync(ct);
    public Task<List<ResultValue>> Texts(Guid id, int offset, int limit, CancellationToken ct) => db.Database.SqlQuery<ResultValue>($"""
        SELECT "QuestionId","Value","Count" FROM (
          SELECT a->>'QuestionId' AS "QuestionId",a->>'Text' AS "Value",
            COUNT(*) OVER(PARTITION BY a->>'QuestionId')::int AS "Count",
            ROW_NUMBER() OVER(PARTITION BY a->>'QuestionId' ORDER BY a->>'Text') AS rn
          FROM api."Submissions" s CROSS JOIN LATERAL jsonb_array_elements(s."AnswersJson"::jsonb) a
          WHERE s."SurveyId"={id} AND length(trim(a->>'Text'))>0
        ) t WHERE rn>{offset} AND rn<={offset + limit} ORDER BY "QuestionId","Value"
        """).ToListAsync(ct);
    public Task<List<ResultFile>> Files(Guid id, int offset, int limit, CancellationToken ct) => db.Database.SqlQuery<ResultFile>($"""
        SELECT "Id","Name","QuestionId","Total" FROM (
          SELECT "Id","Name","QuestionId",COUNT(*) OVER(PARTITION BY "QuestionId")::int AS "Total",
            ROW_NUMBER() OVER(PARTITION BY "QuestionId" ORDER BY "Name","Id") AS rn
          FROM api."Uploads" WHERE "SurveyId"={id} AND "Committed"
        ) t WHERE rn>{offset} AND rn<={offset + limit} ORDER BY "QuestionId","Name","Id"
        """).ToListAsync(ct);
    public IAsyncEnumerable<ResultValue> ExportTexts(Guid id) => db.Database.SqlQuery<ResultValue>($"""
        SELECT a->>'QuestionId' AS "QuestionId",a->>'Text' AS "Value",COUNT(*)::int AS "Count"
        FROM api."Submissions" s CROSS JOIN LATERAL jsonb_array_elements(s."AnswersJson"::jsonb) a
        WHERE s."SurveyId"={id} AND length(trim(a->>'Text'))>0 GROUP BY a->>'QuestionId',a->>'Text'
        ORDER BY a->>'QuestionId',a->>'Text'
        """).AsAsyncEnumerable();
}
