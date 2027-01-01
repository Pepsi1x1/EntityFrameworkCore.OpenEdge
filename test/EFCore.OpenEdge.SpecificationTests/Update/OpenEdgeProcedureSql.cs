using System.Text;

namespace EFCore.OpenEdge.SpecificationTests.Update;

/// <summary>Builds OpenEdge SQL procedures for the mutation patterns in EF Core's specifications.</summary>
internal static class OpenEdgeProcedureSql
{
    private const string BATCH_SEPARATOR = "\nGO\n";
    private const string INSERT_ENTITY = "INSERT INTO __OWNER__.Entity(Id, Name) VALUES(?, ?)";
    private const string UPDATE_ENTITY = "UPDATE __OWNER__.Entity SET Name = ? WHERE Id = ?";
    private const string UPDATE_VERSION =
        "UPDATE __OWNER__.Entity SET Name = ?, ConcurrencyToken = ConcurrencyToken + 1 WHERE Id = ? AND ConcurrencyToken = ?";
    private const string UPDATE_ARGUMENTS = "IN pId INTEGER, IN pName VARCHAR(255)";
    private const string COUNT_RESULT = "SQLResultSet.set(1, stmt.rowCount());\nSQLResultSet.insert();";

    // Allocate keys transactionally in this test's own schema. The insert procedure returns
    // the allocated key through its OUT parameter or result set.
    private const string CREATE_KEYS = "CREATE TABLE __OWNER__.ProcedureKeys (LastId INTEGER NOT NULL)"
        + BATCH_SEPARATOR + "INSERT INTO __OWNER__.ProcedureKeys VALUES (0)" + BATCH_SEPARATOR;

    private const string ALLOCATE_KEY = """
        SQLIStatement reserve = new SQLIStatement("UPDATE __OWNER__.ProcedureKeys SET LastId = LastId + 1");
        reserve.execute();
        SQLCursor key = new SQLCursor("SELECT LastId FROM __OWNER__.ProcedureKeys");
        key.open();
        key.fetch();
        Integer generated = (Integer) key.getValue(1, INTEGER);
        key.close();
        """;

    private const string READ_ADDITIONAL_PROPERTY = """
        SQLCursor data = new SQLCursor("SELECT AdditionalProperty FROM __OWNER__.EntityWithAdditionalProperty WHERE Id = ?");
        data.setParam(1, generated);
        data.open();
        data.fetch();
        SQLResultSet.set(1, (Integer) data.getValue(1, INTEGER));
        data.close();
        """;

    internal static string InsertOutput => Insert(
        "Entity_Insert", "(IN pName VARCHAR(255), OUT pId INTEGER)",
        INSERT_ENTITY, ["generated", "pName"]);

    internal static string InsertResult => Insert(
        "Entity_Insert", "(IN pName VARCHAR(255)) RESULT (NewId INTEGER)",
        INSERT_ENTITY, ["generated", "pName"],
        "SQLResultSet.set(1, generated);\nSQLResultSet.insert();");

    internal static string InsertTwoResults => Insert(
        "Property_Insert", "(IN pName VARCHAR(255)) RESULT (AdditionalProperty INTEGER, NewId INTEGER)",
        "INSERT INTO __OWNER__.EntityWithAdditionalProperty(Id, Name) VALUES(?, ?)", ["generated", "pName"],
        READ_ADDITIONAL_PROPERTY + "\nSQLResultSet.set(2, generated);\nSQLResultSet.insert();");

    internal static string InsertOutputAndResult => Insert(
        "Property_Insert", "(OUT pId INTEGER, IN pName VARCHAR(255)) RESULT (AdditionalProperty INTEGER)",
        "INSERT INTO __OWNER__.EntityWithAdditionalProperty(Id, Name) VALUES(?, ?)", ["generated", "pName"],
        READ_ADDITIONAL_PROPERTY + "\npId = generated;\nSQLResultSet.insert();");

    internal static string Update => Procedure(
        "Entity_Update", "(" + UPDATE_ARGUMENTS + ")",
        UPDATE_ENTITY, ["pName", "pId"]);

    internal static string UpdatePartial => Procedure(
        "Property_Update", "(" + UPDATE_ARGUMENTS + ", IN pValue INTEGER)",
        "UPDATE __OWNER__.EntityWithAdditionalProperty SET Name = ?, AdditionalProperty = ? WHERE Id = ?",
        ["pName", "pValue", "pId"]);

    internal static string UpdateOutputAndCount => Procedure(
        "Property_Update", "(" + UPDATE_ARGUMENTS + ", OUT pValue INTEGER) RESULT (Affected INTEGER)",
        "UPDATE __OWNER__.EntityWithAdditionalProperty SET Name = ? WHERE Id = ?", ["pName", "pId"],
        COUNT_RESULT + "\n" + """
        SQLCursor data = new SQLCursor("SELECT AdditionalProperty FROM __OWNER__.EntityWithAdditionalProperty WHERE Id = ?");
        data.setParam(1, pId);
        data.open();
        data.fetch();
        if (data.found()) pValue = (Integer) data.getValue(1, INTEGER);
        data.close();
        """);

    internal static string Delete => Procedure(
        "Entity_Delete", "(IN pId INTEGER)",
        "DELETE FROM __OWNER__.Entity WHERE Id = ?", ["pId"]);

    internal static string DeleteAndInsert => Delete + BATCH_SEPARATOR + InsertOutput;

    internal static string UpdateCountOutput => Procedure(
        "Entity_Update", "(" + UPDATE_ARGUMENTS + ", OUT pCount INTEGER)",
        UPDATE_ENTITY, ["pName", "pId"], "pCount = stmt.rowCount();");

    internal static string UpdateCountResult => Procedure(
        "Entity_Update", "(" + UPDATE_ARGUMENTS + ") RESULT (Affected INTEGER)",
        UPDATE_ENTITY, ["pName", "pId"], COUNT_RESULT);

    internal static string UpdateVersion => Procedure(
        "Entity_Update", "(IN pId INTEGER, INOUT pVersion INTEGER, IN pName VARCHAR(255), OUT pCount INTEGER)",
        UPDATE_VERSION, ["pName", "pId", "pVersion"],
        "pCount = stmt.rowCount();\nif (pCount == 1) pVersion = pVersion + 1;");

    internal static string UpdateVersionSeparate => Procedure(
        "Entity_Update", "(IN pId INTEGER, IN pVersion INTEGER, IN pName VARCHAR(255), OUT pNew INTEGER, OUT pCount INTEGER)",
        UPDATE_VERSION, ["pName", "pId", "pVersion"],
        "pCount = stmt.rowCount();\nif (pCount == 1) pNew = pVersion + 1;");

    internal static string UpdateUserVersion => Procedure(
        "Property_Update", "(IN pId INTEGER, IN pOld INTEGER, IN pName VARCHAR(255), IN pNew INTEGER, OUT pCount INTEGER)",
        "UPDATE __OWNER__.EntityWithAdditionalProperty SET Name = ?, AdditionalProperty = ? WHERE Id = ? AND AdditionalProperty = ?",
        ["pName", "pNew", "pId", "pOld"], "pCount = stmt.rowCount();");

    internal static string UpdateWithOriginal => Procedure(
        "Entity_Update", "(" + UPDATE_ARGUMENTS + ", IN pOriginal VARCHAR(255))",
        UPDATE_ENTITY + " AND Name = ?", ["pName", "pId", "pOriginal"]);

    internal static string InsertDefault => Insert(
        "Entity_Insert", "(OUT pId INTEGER, INOUT pName VARCHAR(255))",
        INSERT_ENTITY, ["generated", "pName"],
        before: "if (pName == null) pName = \"Some default value\";");

    internal static string InsertTph => Insert(
        "Tph_Insert",
        "(OUT pId INTEGER, IN pType VARCHAR(128), IN pName VARCHAR(255), IN pSecond INTEGER, "
        + "OUT pOutput INTEGER, IN pFirst INTEGER) RESULT (GeneratedValue INTEGER)",
        "INSERT INTO __OWNER__.Tph(Id, Discriminator, Name, Child2InputProperty, Child1Property) VALUES(?, ?, ?, ?, ?)",
        ["generated", "pType", "pName", "pSecond", "pFirst"],
        """
        pId = generated;
        SQLCursor data = new SQLCursor("SELECT Child2OutputParameterProperty, Child2ResultColumnProperty FROM __OWNER__.Tph WHERE Id = ?");
        data.setParam(1, generated);
        data.open();
        data.fetch();
        pOutput = (Integer) data.getValue(1, INTEGER);
        SQLResultSet.set(1, (Integer) data.getValue(2, INTEGER));
        SQLResultSet.insert();
        data.close();
        """);

    internal static string InsertParent => Insert(
        "Parent_Insert", "(OUT pId INTEGER, IN pName VARCHAR(255))",
        "INSERT INTO __OWNER__.Parent(Id, Name) VALUES(?, ?)", ["generated", "pName"]);

    internal static string InsertTpt => InsertParent + BATCH_SEPARATOR + Procedure(
        "Child1_Insert", "(IN pId INTEGER, IN pChild INTEGER)",
        "INSERT INTO __OWNER__.Child1(Id, Child1Property) VALUES(?, ?)", ["pId", "pChild"]);

    internal static string InsertTpc => InsertParent + BATCH_SEPARATOR + Procedure(
        "Child1_Insert", "(OUT pId INTEGER, IN pName VARCHAR(255), IN pChild INTEGER)",
        "INSERT INTO __OWNER__.Child1(Id, Name, Child1Property) VALUES(?, ?, ?)", ["generated", "pName", "pChild"],
        "pId = generated;", ALLOCATE_KEY);

    internal static string InsertAdditional => Insert(
        "Property_Insert", "(IN pName VARCHAR(255), OUT pId INTEGER, IN pValue INTEGER)",
        "INSERT INTO __OWNER__.EntityWithAdditionalProperty(Id, Name, AdditionalProperty) VALUES(?, ?, ?)",
        ["generated", "pName", "pValue"]);

    private static string Insert(
        string name, string signature, string statement, string[] arguments,
        string after = "pId = generated;", string before = "")
    {
        string prepare = ALLOCATE_KEY + "\n" + before;
        return CREATE_KEYS + Procedure(name, signature, statement, arguments, after, prepare);
    }

    private static string Procedure(
        string name, string signature, string statement, string[] arguments, string after = "", string before = "")
    {
        // The SQL compiler requires BEGIN and END on separate lines. All entity data is
        // bound to parameter markers by the procedure, including original concurrency values.
        StringBuilder sql = new StringBuilder();
        sql.AppendLine($"CREATE PROCEDURE \"__OWNER__\".\"{name}\" {signature}");
        sql.AppendLine("BEGIN");
        sql.AppendLine(before);
        sql.AppendLine($"SQLIStatement stmt = new SQLIStatement(\"{statement}\");");
        for (int index = 0; index < arguments.Length; index++)
        {
            sql.AppendLine($"stmt.setParam({index + 1}, {arguments[index]});");
        }

        sql.AppendLine("stmt.execute();");
        sql.AppendLine(after);
        sql.Append("END");
        return sql.ToString();
    }
}
