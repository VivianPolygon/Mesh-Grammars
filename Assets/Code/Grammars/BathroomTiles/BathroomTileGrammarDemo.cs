// Personal
using MeshConcatenation;
// General
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
// Unity
using UnityEngine;

public class BathroomTileGrammarDemo : MonoBehaviour
{
    [SerializeField] private Material[] _materials;
    [SerializeField] private int _seed;

    [SerializeField] private Vector2 _dimensions = new(10, 10);
    [SerializeField] private Vector2 _position = new(-5, -5);
    private Vector2 _dimObsv, _posObsv;

    [SerializeField] private string _testConstraintString;


    private GameObject _displayObj;
    // Unity Testing
    private void Start()
    {
        Box2D testContext = new() {
            Dimensions = _dimensions,
            Position = _position
        };
        Seed seed = new();
        seed.SetSeed(_seed);
    }

    // Updates in real time when context parameters are changed
    private void Update()
    {
        _dimensions = new(Mathf.Max(_dimensions.x, 1), Mathf.Max(_dimensions.y, 1)); // atleast 1 unit required

        if (_dimObsv != _dimensions || _posObsv != _position) {
            if (_displayObj != null) { Destroy(_displayObj); }
            Setup();
        }
        _dimObsv = _dimensions;
        _posObsv = _position;

    }

    private void Setup()
    {
        SquareTiles sqT = new();
        if (_displayObj != null) { DestroyImmediate(_displayObj); }

        Box2D testContext = new() {
            Dimensions = _dimensions,
            Position = _position
        };
        //Debug.Log("Constrants returned: " + ConstraintParser.ParseConstraintString(sqT, _testConstraintString, testContext).ToString());

        Seed seed = new(); seed.SetSeed(_seed);
        List<(Mesh, int)> meshes = BathroomTileGrammarRunner.RunRules(sqT, "X", testContext, seed);

        // Mesh Concatenation
        MeshDataSet[] meshData = new MeshDataSet[meshes.Count];
        for (int i = 0; i < meshes.Count; i++) {
            if (meshes[i].Item2 == 0) { meshData[i] = (new(meshes[i].Item1, new Material[1] { _materials[0] })); }
            else { meshData[i] = (new(meshes[i].Item1, new Material[1] { _materials[1] })); }
        }
        MeshDataSet combinedData = MeshDataSet.ConcatenateMultipleMeshes(meshData);
        Mesh meshCombined = combinedData.GenerateMesh();
        meshCombined.name = "Bathroom Tiles Combined";
        // Unity Display
        _displayObj = new() {
            name = "Bathroom Tile Grammar Display Object"
        };
        _displayObj.AddComponent<MeshFilter>().sharedMesh = meshCombined;
        _displayObj.AddComponent<MeshRenderer>().sharedMaterials = _materials;
    }
}

/// <summary>
/// Run bathroom tile rules to generate a mesh
/// </summary>
public static class BathroomTileGrammarRunner
{
    /// <summary>
    /// Run the grammar rules through for a ruleset
    /// </summary>
    /// <typeparam name="Ruleset"> the ruleset to run </typeparam>
    /// <param name="rulesetInstance"> an instance of the ruleset class </param>
    /// <param name="orginSymbol"> orgin symbol for the grammars, dependent on the ruleset in terms of what it does </param>
    /// <param name="context"> starting Box2D for context </param>
    /// <param name="seed"> seed for any randomness in generation </param>
    /// <returns> set of meshes generated, with their material indicies </returns>
    public static List<(Mesh, int)> RunRules<Ruleset>(Ruleset rulesetInstance, string orginSymbol, Box2D context, Seed seed) where Ruleset : class
    {
        List<MethodInfo> fullRules = GetRuleMethods(typeof(Ruleset));
        // find orgin symbol
        List<MethodInfo> orginRules = new();
        for (int i = 0; i < fullRules.Count; i++) {
            if (fullRules[i].GetCustomAttribute<SplitRuleAttribute>() != null) {
                if (fullRules[i].GetCustomAttribute<SplitRuleAttribute>().Symbol == orginSymbol) {
                    orginRules.Add(fullRules[i]);
                }
            }
        }
        MethodInfo orgin = Seed.SeededRandomListSelect(orginRules, ref seed);
        // run rules

        return RunUntillFill(orgin, context);

        List<(Mesh, int)> RunUntillFill(MethodInfo rule, Box2D box)
        {
            List<(Mesh, int)> output = new();
            object[] input = new object[1] { box };

            // nonterminal
            if (rule.GetCustomAttribute<SplitRuleAttribute>() != null) {
                SplitData[] splits = (SplitData[])rule.Invoke(rulesetInstance, input);
                for (int i = 0; i < splits.Length; i++) {
                    //we have a box and a symbol
                    List<MethodInfo> symbolRules = GetRulesWithSymbol(fullRules, splits[i].Symbol);
                    List<List<MethodInfo>> priorityBatchedRules = BatchRulesByPriority(symbolRules);
                    // from here, we randomly select a rule in the highest (lowest index) batch, test it. if it fails, remove it, keep going.
                    // work way down batches. if we get to the end with no valid rule, throw an error
                    System.Random rand = Seed.GetSeededGenerator(seed);
                    while (priorityBatchedRules.Count > 0) {
                        while (priorityBatchedRules[0].Count > 0) {
                            // random rule selection
                            int selectionIndex = rand.Next(0, priorityBatchedRules[0].Count);
                            MethodInfo ruleSelection = priorityBatchedRules[0][selectionIndex];
                            // test rule constraints
                            if (ProcessRuleConstraints(rulesetInstance, ruleSelection, splits[i].Box)) {
                                // constraints passed, use this one
                                output.AddRange(RunUntillFill(ruleSelection, splits[i].Box));
                                priorityBatchedRules.Clear();
                                break;
                            }
                            else { priorityBatchedRules[0].RemoveAt(selectionIndex); } // failed, remove rule from pool
                        }
                        if (priorityBatchedRules.Count > 0) { priorityBatchedRules.RemoveAt(0); } // all rules in this bracket failed
                    }
                }
            }
            else { //terminal
                (Mesh, int) meshData = ((Mesh, int))rule.Invoke(rulesetInstance, input);
                output.Add(meshData);
            }

            return output;
        }

    }
    /// <summary>
    /// Gets all rules within a ruleset, specified by type
    /// </summary>
    /// <param name="ruleset"> ruleset to search </param>
    /// <returns> list of all rules methods </returns>
    private static List<MethodInfo> GetRuleMethods(Type ruleset)
    {
        MethodInfo[] methods = ruleset.GetMethods(BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Public); // make sure to get pribate fields
        List<MethodInfo> rules = new();
        foreach (MethodInfo method in methods) {
            if (method.GetCustomAttribute<SplitRuleAttribute>() != null) { rules.Add(method); }
            else if (method.GetCustomAttribute<FillRuleAttribute>() != null) { rules.Add(method); }
            // warn user if they specify the rule attribute parent instead of split and fill rule
            else if (method.GetCustomAttribute<RuleAttribute>() != null) { Debug.LogWarning($"Please use attribute {typeof(SplitRuleAttribute).Name} or {typeof(SplitRuleAttribute).Name} instead of their parent {typeof(RuleAttribute).Name} when labeling rules in a ruleset"); }
        }

        return rules;
    }
    /// <summary>
    /// get all rules with a specified symbol
    /// </summary>
    /// <param name="methods"> input of all potential rules (see GetRuleMethods) </param>
    /// <param name="symbol"> symbol to search by </param>
    /// <returns> sublist of valid methods, ones that have the specified symbol </returns>
    private static List<MethodInfo> GetRulesWithSymbol(List<MethodInfo> methods, string symbol)
    {
        List<MethodInfo> output = new();
        for (int i = 0; i < methods.Count; i++) {
            SplitRuleAttribute splitRule = methods[i].GetCustomAttribute<SplitRuleAttribute>();
            if (splitRule != null && splitRule.Symbol == symbol) {
                output.Add(methods[i]);
                continue;
            }
            FillRuleAttribute fillRule = methods[i].GetCustomAttribute<FillRuleAttribute>();
            if (fillRule != null && fillRule.Symbol == symbol) {
                output.Add(methods[i]);
            }
        }

        return output;
    }
    /// <summary>
    /// batch a set of rules by their priority. Creates a list of lists, each list has only rules with the same priority.
    /// The lists are then organized so that their indexes organize their priorities. the lowest index is the highest priority
    /// </summary>
    /// <param name="rules"> rules to sort. See RunRules, and GetRulesWithSymbol </param>
    /// <returns> Creates a list of lists, each list has only rules with the same priority.
    /// The lists are then organized so that their indexes organize their priorities. the lowest index is the highest priority. </returns>
    private static List<List<MethodInfo>> BatchRulesByPriority(List<MethodInfo> rules)
    {
        List<List<MethodInfo>> output = new();
        Dictionary<int, List<MethodInfo>> dictSort = new();
        // get priority values and group rules with same prority into a list together in the dictionary
        for (int i = 0; i < rules.Count; i++) {
            int? priority = rules[i].GetCustomAttribute<SplitRuleAttribute>()?.ConstraintPriority;
            priority ??= rules[i].GetCustomAttribute<FillRuleAttribute>()?.ConstraintPriority;
            if (priority == null) { Debug.LogError("rule was not appropiatly marked with attributes"); continue; }
            else {
                if (dictSort.ContainsKey(priority.Value)) { dictSort[priority.Value].Add(rules[i]); }
                else { dictSort.Add(priority.Value, new() { rules[i] }); }
            }
        }
        // get all discrete priority values, and sort them
        List<int> priorities = new();
        foreach (int priorityBracketValue in dictSort.Keys) { priorities.Add(priorityBracketValue); }
        priorities.Sort();
        priorities.Reverse();
        // construct output. first entry is the highest priority (and value), last is the lowest
        for (int i = 0; i < priorities.Count; i++) { output.Add(dictSort[priorities[i]]); }

        return output;
    }
    /// <summary>
    /// Run a rule's constraints
    /// </summary>
    /// <typeparam name="Ruleset"> ruleset type </typeparam>
    /// <param name="rulesetInstance"> instance of the ruleset </param>
    /// <param name="rule"> rule to check </param>
    /// <param name="context"> box context for the constraints to check </param>
    /// <returns> true if constraint passed, false if it failed </returns>
    private static bool ProcessRuleConstraints<Ruleset>(Ruleset rulesetInstance, MethodInfo rule, Box2D context) where Ruleset : class
    {
        string constraints = rule.GetCustomAttribute<SplitRuleAttribute>()?.Constraints;
        constraints ??= rule.GetCustomAttribute<FillRuleAttribute>()?.Constraints;
        if (constraints == null) { Debug.LogError("rule was not appropiatly marked with attributes"); return false; }
        if (constraints == "") { return true; } // no constraints, always passes
        else { return ConstraintParser.ParseConstraintString(rulesetInstance, constraints, context); }
    }
}

/// <summary>
/// Core data representation of a box for thye grammar system
/// </summary>
public struct Box2D
{
    public Vector2 Dimensions;
    public Vector2 Position; //lowest coord of the box

    public readonly Mesh GetPlane(Vector3 planeNormal)
    {
        Vector3 p1 = new(Position.x, 0, Position.y);
        Vector3 p2 = new(Position.x + Dimensions.x, 0, Position.y);
        Vector3 p3 = new(Position.x + Dimensions.x, 0, Position.y + Dimensions.y);
        Vector3 p4 = new(Position.x, 0, Position.y + Dimensions.y);

        return MeshDefenitions.GetPlane(p1, p2, p3, p4, planeNormal);
    }
}

#region Attribute Classes

/// <summary>
/// Parent of SplitRule and FillRule attributes. Use these children instead of this.
/// </summary>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = true, Inherited = true)]
public class RuleAttribute : Attribute
{
    public readonly string Symbol;
    public readonly int ConstraintPriority;
    public readonly string Constraints;

    public RuleAttribute(string symbol, string constraints = "")
    {
        Symbol = symbol;
        ConstraintPriority = 0;
        Constraints = constraints;
    }
    public RuleAttribute(string symbol, int constraintPriority, string constraints = "")
    {
        Symbol = symbol;
        ConstraintPriority = constraintPriority;
        Constraints = constraints;
    }
}
/// <summary>
/// Mark rule as a split rule, meaning it produces more boxes, and not fills
/// </summary>
public class SplitRuleAttribute : RuleAttribute
{
    public SplitRuleAttribute(string symbol, string constraints = "") : base(symbol, constraints) { }
    public SplitRuleAttribute(string symbol, int constraintPriority, string constraints = "") : base(symbol, constraintPriority, constraints) { }
}
/// <summary>
/// Mark a rule as a fill rule, resulting in geometry
/// </summary>
public class FillRuleAttribute : RuleAttribute
{
    public FillRuleAttribute(string symbol, string constraints = "") : base(symbol, constraints) { }
    public FillRuleAttribute(string symbol, int constraintPriority, string constraints = "") : base(symbol, constraintPriority, constraints) { }
}

#endregion

/// <summary>
/// Core data about a split
/// </summary>
public struct SplitData
{
    public Box2D Box;
    public string Symbol;
}

/// <summary>
/// 2D axis enumeration for easing authorship
/// </summary>
public enum Axis { X, Y }

// "Borrowed" from music grammar system. useful for seeding. 
/// <summary>
/// Incrementable seed for generator randomness
/// Features a nullable integer internaly as seed
/// Has a "BaseSeed" value, and a "ActiveSeed" value. The active seed is set to the base seed when set.
/// Only the ActiveSeed is modified by incrementation. The BaseSeed remains unchanged
/// </summary>
public class Seed
{
    /// <summary>
    /// Check if the seed exists
    /// </summary>
    public bool HasSeed => _baseSeed.HasValue;
    /// <summary>
    /// read the base seed
    /// </summary>
    public int BaseSeed { get { return _baseSeed ?? int.MinValue; } }
    /// <summary>
    /// Read the seed + its incrementation
    /// </summary>
    public int ActiveSeed { get { return _activeSeed ?? int.MinValue; } }

    private int? _activeSeed;
    private int? _baseSeed;

    /// <summary>
    /// Set the base seed and resets active seed back to the base seed
    /// </summary>
    /// <param name="value"> base value of the new seed </param>
    public void SetSeed(int? value)
    {
        _baseSeed = value.HasValue ? value.Value : null;
        _activeSeed = value.HasValue ? value.Value : null;
    }

    /// <summary>
    /// Change the value of the active seed by a specified number
    /// </summary>
    /// <param name="increment"> number to add to the active seed </param>
    /// <returns> new ActiveSeed Value. if the seed is clear returns the integer minimum </returns>
    public int IncrementSeed(int increment = 1)
    {
        if (_activeSeed != null) {
            _activeSeed += increment;
            return _activeSeed.Value;
        }
        else { return int.MinValue; }
    }

    /// <summary>
    /// Remove the seed, setting its values to null
    /// </summary>
    public void ClearSeed()
    {
        _baseSeed = null;
        _activeSeed = null;
    }

    /// <summary>
    /// Gets a system.Random seeded with the ActiveSeed. if seed is clear, a unseeded generator is created. Increments the active seed before using it
    /// </summary>
    /// <param name="seed"> seed to get a generator from </param>
    /// <param name="incrementGenerator"> amount to increment seed by. Set to 0 to not increment at all. 1 is the default. </param>
    /// <returns> Seeded (or unseeded if seed class instance or it's seed are null) system.random number generator </returns>
    public static System.Random GetSeededGenerator(Seed seed, int incrementGenerator = 1) => (seed != null && seed.HasSeed) ? new(seed.IncrementSeed(incrementGenerator)) : new();

    /// <summary>
    /// Get a randomly selected index for a list
    /// </summary>
    /// <typeparam name="T"> list type </typeparam>
    /// <param name="list"> list </param>
    /// <param name="seed"> seed </param>
    /// <returns></returns>
    public static T SeededRandomListSelect<T>(List<T> list, ref Seed seed)
    {
        System.Random rand = Seed.GetSeededGenerator(seed);
        return list[rand.Next(0, list.Count)];
    }

}

/// <summary>
/// For parsing constraint strings
/// </summary>
public static class ConstraintParser
{
    /// <summary>
    /// Binds strings that represent math operators to a integer priority (item 1) and a function for performing the operation (item 2)
    /// Parentheses not included, handled seperatly
    /// </summary>
    public static readonly Dictionary<string, (int, Func<float, float, float>)> MATHOPERATORS = new() {
        { "+", (0, (a, b) => { return a + b; }) }, { "-", (0, (a, b) => { return a - b; }) },
        { "*", (1, (a, b) => { return a * b; }) }, { "/", (1, (a, b) => { return a / b; }) },
        { "%", (1, (a, b) => { return a % b; }) },
    };
    /// <summary>
    /// Binds strings that represent logic operators to a function for performing the operation
    /// </summary>
    public static readonly Dictionary<string, Func<float, float, bool>> LOGICOPERATORS = new() {
        { "<", (a, b) => { return a < b; } }, { ">", (a, b) => { return a > b; } }, // greater than, less than
        { "<=", (a, b) => { return a <= b; } }, { ">=", (a, b) => { return a >= b; } }, // greater, less + equal
        { "==", (a, b) => { return Mathf.Approximately(a, b); } }, { "!=", (a, b) => { return !Mathf.Approximately(a, b); } }, // equal, not equal
    };
    /// <summary>
    /// Binds strings to box context variables. All letters should be lowercase to avoid casing issues when checking later (author input is converted to lower)
    /// </summary>
    public static readonly Dictionary<string, Func<Box2D, float>> BOXVARIABLES = new() {
        { "dim.x", (box) => {return box.Dimensions.x; } },
        { "dim.y", (box) => {return box.Dimensions.y; } },
        { "pos.x", (box) => {return box.Position.x; } },
        { "pos.y", (box) => {return box.Position.y; } },
    };
    /// <summary>
    /// Binds parentheses together and makes checking simple
    /// </summary>
    public static readonly Dictionary<string, string> BRACKETBINDINGS = new() {
        { "(", ")" }, { ")", "(" },
        { "[", "]" }, { "]", "[" }, // allows authoring with square brackets
        { "{", "}" }, { "}", "{" }, // allows authoring with square brackets
    };

    /// <summary>
    /// Determines if a set of constraints holds
    /// </summary>
    /// <typeparam name="RulesetType"> type of the ruleset the constraints are for </typeparam>
    /// <param name="rulesetInstance"> instant of the ruleset class </param>
    /// <param name="constraintString"> string for constraints, can contain multiple constraint statements </param>
    /// <param name="context"> box context for the split </param>
    /// <returns> true if the constraint passed, false if it failed </returns>
    public static bool ParseConstraintString<RulesetType>(RulesetType rulesetInstance, string constraintString, Box2D context) where RulesetType : class
    {
        /* SPECS
        // multimodal, can specify math directly, or a method name. methods will have attributes.
        // multiple constraints can be specified
        // multiple modes can be used in one constraint set
        // formatting, "statement". statements are an invocation of a constraint. can be chained together
        // String statement: "var > #"
        // Method statement: "MethodName"
        // changing statements - "var > 0, MethodNameA, MethodNameB, var < 6"
        // use commas

        // String statements --

        // Variable links
        // All splits have a box data. Specific chars can be used for the four relevant values
        // Dimensions: Dim.x, Dim.y
        // Position: Pos.x, Pos.y

        // Logic symbols
        // standard comparison symbols can be used. We here are strictly intrested in numeric comparison
        // Symbols -
        // Logic: <, >, <=, >=, ==, !=
        // Math: +, -, /, *, %, (, )
        
        // Numbers, Parameters
        // hardcoded numbers can be written in directly
        // parameters should be written in such a way as to be convertable to reflections calls. Not important for first draft, circle back

        // string statements can be converted into an anon function that fits the constraints signature pattern

        // Method statements --

        // Methodname should be written out in plain text. It must take in a Box, and return a bool
        // it is worked out with reflection
        // nudge the user about their spelling if it isin't found, this is prone to typos

        */

        // if an empty or null string is, return true function (no constraints)
        if (constraintString == null || constraintString.Length == 0) { return true; }


        // statement extraction - look for commas
        string[] statements = constraintString.Split(',', StringSplitOptions.RemoveEmptyEntries);
        for(int i = 0; i < statements.Length; i++) { statements[i] = statements[i].Trim(); }
        
        // we need to make sure the statements are valid, and map to a format. 
        // we can tell whats a method by it only having alphanumeric characters. all non-methods will have some sort of non-alphanumeric
        foreach (string statement in statements) {
            bool isMethod = true;
            for(int i = 0; i < statement.Length; i++) {
                if (!char.IsLetterOrDigit(statement[i])) { 
                    isMethod = false; 
                    break; 
                }
            }
            if (isMethod) {
                // get the method
                MethodInfo method = typeof(RulesetType).GetMethod(statement, BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Public);
                if (!(bool)method.Invoke(rulesetInstance, new object[1] { context })) { return false; }
            }
            else {
                // process the statement as string
                string[] symbols = statement.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                string[] symbolsSplit = SymbolSplit(symbols);
                bool outcome = ProcessComparisons(ProcessSymbolMath(symbolsSplit, context), context);
                if(!outcome) { return false; }
            }
        }

        return true;


        string[] ProcessSymbolMath(string[] symbols, Box2D box)
        {

            // first, sort out brackets
            Stack<int> bracketStarts = new();
            Queue<(int, int)> bracketSymbolIndexRanges = new(); // excludes brackets themselves

            for(int i = 0; i < symbols.Length; i++) {
                if (BRACKETBINDINGS.Keys.Contains(symbols[i])) {
                    // is it a closing bracket?
                    if(bracketStarts.Count > 0 && BRACKETBINDINGS[symbols[bracketStarts.Peek()]] == symbols[i]) {
                        // closing bracket
                        bracketSymbolIndexRanges.Enqueue((bracketStarts.Pop() + 1, i - 1));
                    }
                    else { bracketStarts.Push(i); } // opening bracket
                }
            }

            // second, process brackets
            List<string> symbolList = symbols.ToList();
            while (bracketSymbolIndexRanges.Count > 0) {
                (int, int) range = bracketSymbolIndexRanges.Dequeue();
                string producedSymbol = PerformMathSequence(symbolList.GetRange(range.Item1, range.Item2 - range.Item1 + 1).ToArray(), box);
                int substitutionLength = range.Item2 - range.Item1 + 3;
                symbolList[range.Item1 - 1] = producedSymbol;
                for(int i = range.Item1 + substitutionLength; i < symbolList.Count; i++) {
                    symbolList[i - substitutionLength] = symbolList[i - 1]; // overwrite
                }
                symbolList.RemoveRange(symbolList.Count - substitutionLength, substitutionLength - 1);

                // because we adjusted the array indexing, we need to also adjust the bracket indexing
                Queue<(int, int)> tempBracketSymbolIndexRanges = new();
                foreach ((int, int) indexRange in bracketSymbolIndexRanges) {
                    (int, int) currentRange = indexRange;
                    if(indexRange.Item1 > range.Item2) { currentRange.Item1 -= (substitutionLength - 1); }
                    if(indexRange.Item2 > range.Item2) { currentRange.Item2 -= (substitutionLength - 1); }
                    tempBracketSymbolIndexRanges.Enqueue(currentRange);
                }
                bracketSymbolIndexRanges = tempBracketSymbolIndexRanges; //overwrite with updated ranges

            }


            // final processing after brackets
            if (symbolList.Count > 3) {
                string symbol = PerformMathSequence(symbolList.GetRange(0, symbolList.Count - 2).ToArray(), box);
                string[] output = new string[3] { symbol, symbolList[^2], symbolList[^1] };
                return output;
                
            }
            else { return symbolList.ToArray(); }


            string PerformMathSequence(string[] symbols, Box2D box)
            {
                // first, convert variables to values
                symbols = VariableConvert(symbols, box);

                // second, get operator priorities
                List<int> priorities = new();
                foreach ((int, Func<float, float, float>) value in MATHOPERATORS.Values) {
                    if (!priorities.Contains(value.Item1)) { priorities.Add(value.Item1); }
                }
                priorities.Sort();
                priorities.Reverse(); // highest to lowest

                // third, perform operations
                List<string> symbolList = symbols.ToList();
                for (int j = 0; j < priorities.Count; j++) {
                    int priority = priorities[j];
                    for (int i = 1; i < symbolList.Count; i++) {
                        if (MATHOPERATORS.TryGetValue(symbolList[i], out (int, Func<float, float, float>) @operator) && @operator.Item1 == priority) {
                            float operationResult = @operator.Item2(float.Parse(symbolList[i - 1]), float.Parse(symbolList[i + 1]));
                            // adjust array
                            symbolList[i - 1] = operationResult.ToString(); // writes result
                            for (int k = i + 2; k < symbolList.Count; k++) {
                                symbolList[k - 2] = symbolList[k]; // shift over by two, overwriting used up values
                            }
                            // remove last two entries
                            symbolList.RemoveAt(symbolList.Count - 1);
                            symbolList.RemoveAt(symbolList.Count - 1);
                            i--;
                        }
                    }
                }

                return symbolList[0];
            }





        }

        string[] VariableConvert(string[] symbols, Box2D box)
        {
            for (int i = 0; i < symbols.Length; i++) {
                if (BOXVARIABLES.ContainsKey(symbols[i].ToLower())) {
                    symbols[i] = BOXVARIABLES[symbols[i].ToLower()].Invoke(box).ToString(); // overwrite with variable converted to string
                }
            }
            return symbols;
        }

        bool ProcessComparisons(string[] symbols, Box2D box)
        {
            symbols = VariableConvert(symbols, box);
            return LOGICOPERATORS[symbols[1]].Invoke(float.Parse(symbols[0]), float.Parse(symbols[2]));
        }

        // in the case of condensed writing, seperates out the symbols (i.e [2-3] becomes [ 2 - 3 ] )
        string[] SymbolSplit(string[] symbols)
        {
            HashSet<string> extantSymbols = new();
            List<string> symbolOutput = new();

            // 1. populate extant symbols
            int maxSymbolLength = 1;
            foreach (string symbol in MATHOPERATORS.Keys) { 
                extantSymbols.Add(symbol); 
                maxSymbolLength = symbol.Length > maxSymbolLength ? symbol.Length : maxSymbolLength; 
            }
            foreach (string symbol in LOGICOPERATORS.Keys) {
                extantSymbols.Add(symbol);
                maxSymbolLength = symbol.Length > maxSymbolLength ? symbol.Length : maxSymbolLength;
            }
            foreach (string symbol in BRACKETBINDINGS.Keys) { 
                extantSymbols.Add(symbol);
                maxSymbolLength = symbol.Length > maxSymbolLength ? symbol.Length : maxSymbolLength;
            }

            // 2. check and split/add
            List<string> splittingSymbols = symbols.ToList();
            for(int l = maxSymbolLength; l > 0; l--) {
                for(int i = 0; i < splittingSymbols.Count; i++) {
                    for(int j = 0; j < splittingSymbols[i].Length - l + 1; j++) {
                        string symbolSlice = splittingSymbols[i][j..(j+l)]; //gets slice of symbol
                        string symbol = splittingSymbols[i];
                        if (extantSymbols.Contains(symbolSlice) && symbol.Length > l) {
                            // substring matches a symbol
                            if (j > 0) { splittingSymbols.Insert(i, symbol[0..j]); i++; } // before
                            if (j + l < symbol.Length) { splittingSymbols.Insert(i + 1, symbol[(j+l)..symbol.Length]); } // after
                            splittingSymbols[i] = symbolSlice;
                            i--;
                            j = 0;
                        }
                    }
                }
            }

            symbolOutput = splittingSymbols;
            return symbolOutput.ToArray();
        }
    }
}

/// <summary>
/// Vector2 Extensions for use with Axis enumeration
/// </summary>
public static class Vector2Extensions
{
    public static float GetBoxAxisComponent(this Vector2 v, Axis axis) => (axis == Axis.X) ? v.x : v.y;
    public static void SetBoxAxisComponent(ref this Vector2 v, Axis axis, float value)
    {
        if (axis == Axis.X) { v.x = value; }
        else { v.y = value; }
    }
}

/// <summary>
/// Parent class for rulesets that include splitting functions such as Split and Inset
/// </summary>
public class Ruleset
{
    #region Splitting Functions

    // --- SPLITTING, standard split operation

    // assume movement from left to right, top to bottom
    // for now, only acknowledge absolute units (positive)
    /// <summary>
    ///perform splits and write to array
    /// </summary>
    /// <param name="box"> box for context </param>
    /// <param name="axis"> axis to split along </param>
    /// <param name="split"> numeric split value, absolute sizes </param>
    /// <param name="extraSplits"> additional split values </param>
    /// <returns> array of split boxes </returns>
    protected SplitData[] Split(Box2D box, Axis axis, (string, string, float) split, params (float, string)[] extraSplits)
    {
        // set up output
        Box2D[] boxResults = new Box2D[extraSplits.Length + 2];
        SplitData[] splits = new SplitData[boxResults.Length];

        // get the first box
        boxResults[0] = box;
        boxResults[0].Dimensions.SetBoxAxisComponent(axis, split.Item3);
        float startPoint = box.Position.GetBoxAxisComponent(axis);
        float axisOffset = split.Item3;

        // gets the extra splits' box
        for (int i = 1; i < extraSplits.Length + 1; i++) {
            boxResults[i] = box;
            boxResults[i].Dimensions.SetBoxAxisComponent(axis, extraSplits[i - 1].Item1);
            boxResults[i].Position.SetBoxAxisComponent(axis, axisOffset + startPoint);
            axisOffset += extraSplits[i - 1].Item1;
        }

        // gets the last box
        boxResults[^1] = box;
        boxResults[^1].Dimensions.SetBoxAxisComponent(axis, box.Dimensions.GetBoxAxisComponent(axis) - axisOffset);
        boxResults[^1].Position.SetBoxAxisComponent(axis, axisOffset + startPoint);

        // incorporate the symbols, change to splits
        splits[0] = new() { Box = boxResults[0], Symbol = split.Item1 };
        splits[1] = new() { Box = boxResults[1], Symbol = split.Item2 };
        for (int i = 2; i < boxResults.Length; i++) { splits[i] = new() { Box = boxResults[i], Symbol = extraSplits[i - 2].Item2 }; }

        return splits;
    }

    // --- INSETTING, macro for a series of splits to create a square in a square

    /// <summary>
    /// Inset a box within the same footprint, good for trim and grout
    /// </summary>
    /// <param name="box"> box to inset </param>
    /// <param name="xPercent"> percentage of width to be taken up by insetting (split between both sides) </param>
    /// <param name="yPercent"> percentage of height to be taken up by insetting (split between both sides) </param>
    /// <param name="symbolCenter"> symbol for the central box </param>
    /// <param name="symbolTop"> symbol for the top box </param>
    /// <param name="symbolRight"> symbol for the right box </param>
    /// <param name="symbolBottom"> symbol for the bottom box </param>
    /// <param name="symbolLeft"> symbol for the left box </param>
    /// <returns> array of five splits. 0 = center. 1 = top, 2 = right, 3 = bottom, 4 = left </returns>
    protected SplitData[] Inset(Box2D box, float xPercent, float yPercent, string symbolCenter, string symbolTop, string symbolRight, string symbolBottom, string symbolLeft)
    {
        Box2D[] outputBoxes = new Box2D[5];
        xPercent = Mathf.Clamp01(xPercent);
        yPercent = Mathf.Clamp01(yPercent);

        float borderXScale = box.Dimensions.x * xPercent * 0.5f;
        float borderYScale = box.Dimensions.y * yPercent * 0.5f;

        // center
        outputBoxes[0].Position = new(box.Position.x + borderXScale, box.Position.y + borderYScale);
        outputBoxes[0].Dimensions = new(box.Dimensions.x * (1 - xPercent), box.Dimensions.y * (1 - yPercent));
        // top
        outputBoxes[1].Position = new(box.Position.x, box.Position.y + box.Dimensions.y - borderYScale);
        outputBoxes[1].Dimensions = new(box.Dimensions.x, borderYScale);
        // right
        outputBoxes[2].Position = new(box.Position.x + box.Dimensions.x - borderXScale, box.Position.y + borderYScale);
        outputBoxes[2].Dimensions = new(borderXScale, box.Dimensions.y - (borderYScale * 2));
        // bottom
        outputBoxes[3].Position = new(box.Position.x, box.Position.y);
        outputBoxes[3].Dimensions = new(box.Dimensions.x, borderYScale);
        // left
        outputBoxes[4].Position = new(box.Position.x, box.Position.y + borderYScale);
        outputBoxes[4].Dimensions = new(borderXScale, box.Dimensions.y - (borderYScale * 2));

        return new SplitData[5]{
            new(){Box = outputBoxes[0], Symbol = symbolCenter},
            new(){Box = outputBoxes[1], Symbol = symbolTop},
            new(){Box = outputBoxes[2], Symbol = symbolRight},
            new(){Box = outputBoxes[3], Symbol = symbolBottom},
            new(){Box = outputBoxes[4], Symbol = symbolLeft},
        };
    }

    // Useful for simplifying authorship. Often all edges will map to the same symbol, such as a grout fill,
    // so this option to specify the edges as one symbol, that is then instantiated to each edge individually is useful

    /// <summary>
    /// Inset a box within the same footprint, good for trim and grout
    /// </summary>
    /// <param name="box"> box to inset </param>
    /// <param name="xPercent"> percentage of width to be taken up by insetting (split between both sides) </param>
    /// <param name="yPercent"> percentage of height to be taken up by insetting (split between both sides) </param>
    /// <param name="symbolCenter"> symbol for the central box </param>
    /// <param name="symbolsEdges"> symbol for the edge boxes </param>
    /// <returns> array of five splits. 0 = center. 1 = top, 2 = right, 3 = bottom, 4 = left </returns>
    protected SplitData[] Inset(Box2D box, float xPercent, float yPercent, string symbolCenter, string symbolsEdges) => Inset(box, xPercent, yPercent, symbolCenter, symbolsEdges, symbolsEdges, symbolsEdges, symbolsEdges);
    /// <summary>
    /// Inset a box within the same footprint, good for trim and grout
    /// </summary>
    /// <param name="box"> box to inset </param>
    /// <param name="insetPercent"> percentage of width and height to be taken up by insetting (split between both sides) </param>
    /// <param name="symbolCenter"> symbol for the central box </param>
    /// <param name="symbolTop"> symbol for the top box </param>
    /// <param name="symbolRight"> symbol for the right box </param>
    /// <param name="symbolBottom"> symbol for the bottom box </param>
    /// <param name="symbolLeft"> symbol for the left box </param>
    /// <returns> array of five splits. 0 = center. 1 = top, 2 = right, 3 = bottom, 4 = left </returns>
    protected SplitData[] Inset(Box2D box, float insetPercent, string symbolCenter, string symbolTop, string symbolRight, string symbolBottom, string symbolLeft) => Inset(box, insetPercent, insetPercent, symbolCenter, symbolTop, symbolRight, symbolBottom, symbolLeft);
    /// <summary>
    /// Inset a box within the same footprint, good for trim and grout
    /// </summary>
    /// <param name="box"> box to inset </param>
    /// <param name="insetPercent"> percentage of width and height to be taken up by insetting (split between both sides) </param>
    /// <param name="symbolCenter"> symbol for the central box </param>
    /// <param name="symbolsEdges"> symbol for the edge boxes </param>
    /// <returns> array of five splits. 0 = center. 1 = top, 2 = right, 3 = bottom, 4 = left </returns>
    protected SplitData[] Inset(Box2D box, float insetPercent, string symbolCenter, string symbolsEdges) => Inset(box, insetPercent, insetPercent, symbolCenter, symbolsEdges, symbolsEdges, symbolsEdges, symbolsEdges);

    // --- SYMBOL TRANSFER, shorthad for keeping a box as is, but changing it's symbol

    protected SplitData[] SymbolTransfer(Box2D box, string newSymbol) => new SplitData[1] { new() { Box = box, Symbol = newSymbol } };


    #endregion
}
