// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using System.Text;

namespace Xena.XPath.Tests.Conformance;

/// <summary>
/// Runs the whole QT3 catalog (or the test sets selected by
/// <c>qt3.only</c>), a port of Go's <c>TestQT3</c>/<c>runSet</c>.
/// Test sets run concurrently, each with its own document cache; the result
/// is independent of the scheduling.
/// </summary>
public sealed class QT3Runner
{
    private const int MaxExprLen = 90;

    private readonly QT3Settings settings;
    private readonly DateTimeOffset now = DateTimeOffset.Now;

    /// <summary>Create a runner.</summary>
    public QT3Runner(QT3Settings settings)
    {
        this.settings = settings;
    }


    private static string Cut(string s, int max)
    {
        var oneLine = global::Xena.XPath.Numerics.JavaText.Strip(s).Replace('\n', ' ').Replace('\r', ' ');
        return oneLine.Length > max ? oneLine[0..max] : oneLine;
    }


    private static string DescribeWant(QT3TestCase @case)
    {
        var assertion = @case.Result;
        if (assertion == null)
            return "";
        if (assertion.Children.Count != 0)
        {
            var sb = new StringBuilder(assertion.Kind).Append('(');
            foreach (var child in assertion.Children)
            {
                if (sb[sb.Length - 1] != '(')
                    sb.Append(", ");
                sb.Append(child.Kind).Append(':').Append(Cut(child.Value, MaxExprLen));
            }
            return sb.Append(')').ToString();
        }
        return assertion.Kind + ":" + Cut(assertion.Value, MaxExprLen);
    }

    /// <summary>
    /// Read and run one test set with a fresh document cache and case runner.
    /// Per case: the dependencies of the set and the case are combined and
    /// checked with QT3Dependencies.getSkipReason(java.util.List); the
    /// environment is the inline one, the empty environment (base directory of
    /// the set) if there is none, or a referenced one looked up first among the
    /// set's and then among the catalog's named environments (unknown name: the
    /// case fails with <c>harness:env-missing</c>). The outcome of
    /// QT3CaseRunner.run is counted; for a fail, a
    /// <c>FAIL name [reason] expr=... want=... got=...</c> line is kept if
    /// fail lines are collected. A case whose expected error was raised with
    /// another code (reason QT3Outcome.NOTE_ERROR_CODE, pass or fail) is
    /// also recorded as <c>name want=... got=...</c> code mismatch. A test-set file that cannot be read gives a
    /// result with only a load error.
    /// </summary>
    private QT3SetResult RunSet(QT3Catalog catalog, QT3Catalog.TestSetRef @ref)
    {
        if (this.settings.Progress)
            Console.Error.WriteLine("SET " + @ref.File);
        QT3TestSet set;
        try
        {
            set = QT3CatalogReader.ReadTestSet(Path.Combine(catalog.RootDir, @ref.File));
        }
        catch (IOException ex)
        {
            var failed = new QT3SetResult(@ref.Name);
            failed.SetLoadError(ex.Message);
            return failed;
        }
        var ret = new QT3SetResult(set.Name.Length == 0 ? @ref.Name : set.Name);
        var docs = new QT3DocumentCache();
        var caseRunner = new QT3CaseRunner(this.now, this.settings.StrictCode);
        var collect = this.settings.IsCollectFailLines;

        foreach (var @case in set.TestCases)
        {
            var deps = new List<QT3Dependency>(set.Dependencies);
            deps.AddRange(@case.Dependencies);
            var skip = QT3Dependencies.GetSkipReason(deps);
            if (skip != null)
            {
                ret.AddSkip(skip);
                continue;
            }

            var env = @case.Environment;
            if (env == null)
                env = new QT3Environment("", "", set.Dir);
            else
                if (env.IsReference)
                {
                    var found = set.Environments.GetValueOrDefault(env.Ref);
                    if (found == null)
                        found = catalog.Environments.GetValueOrDefault(env.Ref)!;
                    if (found == null)
                    {
                        ret.AddFail(@case.Name, "harness:env-missing", collect ? "FAIL " + @case.Name + " [harness:env-missing] env=" + env.Ref : null);
                        continue;
                    }
                    env = found;
                }

            var environmentSkip = QT3Dependencies.GetEnvironmentSkipReason(env);
            if (environmentSkip != null)
            {
                ret.AddSkip(environmentSkip);
                continue;
            }

            var result = caseRunner.Run(@case, deps, env, set.Dir, docs);
            var outcome = result.Outcome;
            if (QT3Outcome.NoteErrorCode.Equals(outcome.Reason))
                ret.AddCodeMismatch(@case.Name +
                    " want=" +
                    DescribeWant(@case) +
                    " got=" +
                    Cut(result.Got, 2 * MaxExprLen));
            switch (outcome.Status)
            {
                case QT3Status.Pass:
                    ret.AddPass();
                    break;
                case QT3Status.Skip:
                    ret.AddSkip(outcome.Reason);
                    break;
                default:
                    ret.AddFail(@case.Name, outcome.Reason, collect
                        ? "FAIL " + @case.Name + " [" + outcome.Reason + "] expr=" + Cut(@case.TestExpr, MaxExprLen) + " want=" + DescribeWant(@case) +
                            " got=" + Cut(result.Got, 2 * MaxExprLen)
                        : null);
                    break;
            }
        }
        return ret;
    }

    /// <summary>
    /// Run the catalog: read <c>catalog.xml</c>, keep the test sets whose
    /// name contains <c>qt3.only</c> (all if it is empty), and run them
    /// on a fixed thread pool with one thread per available processor (one
    /// with <c>qt3.seq=true</c>). Results are collected in catalog order;
    /// a set whose run threw is recorded with a "harness error" load error
    /// instead of aborting the run.
    /// </summary>
    public QT3RunResult Run()
    {
        var catalog = QT3CatalogReader.ReadCatalog(this.settings.CatalogFile);
        var refs = catalog.TestSets.Where(x => this.settings.Only.Length == 0 || x.Name.Contains(this.settings.Only, StringComparison.Ordinal)).ToList();
        var results = new QT3SetResult[refs.Count];
        var options = new ParallelOptions { MaxDegreeOfParallelism = this.settings.Sequential ? 1 : Math.Max(1, Environment.ProcessorCount) };
        Parallel.For(0, refs.Count, options, i =>
        {
            try
            {
                results[i] = this.RunSet(catalog, refs[i]);
            }
            catch (Exception ex)
            {
                // RunSet guards every case, so this is a harness bug
                var broken = new QT3SetResult(refs[i].Name);
                broken.SetLoadError("harness error: " + ex);
                results[i] = broken;
            }
        });
        return new QT3RunResult([.. results]);
    }

    /// <summary>
    /// Run, print the summary (and fail lines if requested) and write the
    /// output files.
    /// </summary>
    public QT3RunResult RunAndReport()
    {
        var ret = this.Run();
        if (this.settings.IsCollectFailLines)
        {
            foreach (var set in ret.AllSets)
            {
                foreach (var line in set.FailLines)
                {
                    Console.WriteLine(line);
                }
            }
        }

        Console.Write(ret.Summary);
        ret.WriteFiles(this.settings.OutDir);
        Console.WriteLine("fail list written to " + Path.GetFullPath(Path.Combine(this.settings.OutDir, "qt3-fails.txt")));
        return ret;
    }
}
