// Personal
using MeshConcatenation;
// General
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
// Unity
using UnityEngine;

public class BathroomTileGrammars : MonoBehaviour
{
    // we need a means to define boxes, to split them, and to define rules for this. 
    // our tile generator will be provided an arbitrary "context", plane of arbitrary size. This is our orgin. 

    // Todo
    // 1. MAKE RULES ASSIGN SYMBOL TO BOXES WITHIN SPLIT (An Inset) FUNCTION, MAKES THEM TAKE ONE LINE TO WRITE     | X
    // 2. ORGIN RULE CAN BE SEPERATE ATTRIBUTE, REMOVE TRUE/FALSE AT START OF RULE ATTRIBUTE                        | X
    // 3. EXPLORE CONSTRAINTS AS STRINGS, SHOULD BE ABLE TO MAKE BOTH BASIC STRING EXPRESSIONS, AND CLASS BASED     | O
    // 4. EXPLORE DEFAULTS FOR PRIORITIES                                                                           | O





    [SerializeField] private Material[] _materials;
    [SerializeField] private int _seed;

    [SerializeField] private Vector2 _dimensions = new(10, 10);
    [SerializeField] private Vector2 _position = new(-5, -5);
    private Vector2 _dimObsv, _posObsv;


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
        SquareTiles sqT = new();
        //BrickTiles brT = new();
        //ElleryLilac elT = new();

        List<(Mesh, int)> meshes = RunRules(sqT, typeof(SquareTiles), testContext, seed);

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

    // Updates in real time when context parameters are changed
    private void Update()
    {
        _dimensions = new(Mathf.Max(_dimensions.x, 1), Mathf.Max(_dimensions.y, 1)); // atleast 1 unit required

        if (_dimObsv != _dimensions || _posObsv != _position) {
            if (_displayObj != null) { Destroy(_displayObj); }
            Start();
        }

        _dimObsv = _dimensions;
        _posObsv = _position;
    }



    public List<(Mesh, int)> RunRules(object caller, Type ruleset, Box2D context, Seed seed)
    {


        if (ruleset.GetCustomAttribute<RuleSetAttribute>() == null) {
            Debug.LogError("Non-Ruleset class was inputted into RunRules. Make sure to mark your Rulesets with the [RuleSet] attribute");
            return new();
        }

        List<MethodInfo> fullRules = GetRuleMethods(ruleset);
        List<Type> constraints = GetConstraints(ruleset);

        // find orgin symbol
        List<MethodInfo> orginRules = new();
        for (int i = 0; i < fullRules.Count; i++) {
            if (fullRules[i].GetCustomAttribute<SplitRuleAttribute>() != null) {
                if (fullRules[i].GetCustomAttribute<OrginRuleAttribute>() != null) { orginRules.Add(fullRules[i]); }
            }
        }
        MethodInfo orgin = SeededRandomListSelect(orginRules, seed);
        // run rules

        return RunUntillFill(orgin, context);

        List<(Mesh, int)> RunUntillFill(MethodInfo rule, Box2D box)
        {
            List<(Mesh, int)> output = new();
            object[] input = new object[1] { box };

            // nonterminal
            if (rule.GetCustomAttribute<SplitRuleAttribute>() != null) {
                SplitData[] splits = (SplitData[])rule.Invoke(caller, input);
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
                            if (ProcessRuleConstraints(ruleSelection, splits[i].Box)) {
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
                (Mesh, int) meshData = ((Mesh, int))rule.Invoke(caller, input);
                output.Add(meshData);
            }

            return output;
        }



    }


    private List<MethodInfo> GetRuleMethods(Type ruleset)
    {
        MethodInfo[] methods = ruleset.GetMethods(BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Public);
        List<MethodInfo> rules = new();
        foreach (MethodInfo method in methods) {
            if (method.GetCustomAttribute<SplitRuleAttribute>() != null) { rules.Add(method); }
            if (method.GetCustomAttribute<FillRuleAttribute>() != null) { rules.Add(method); }
        }

        return rules;
    }

    private List<MethodInfo> GetRulesWithSymbol(List<MethodInfo> methods, char symbol)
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

    private List<List<MethodInfo>> BatchRulesByPriority(List<MethodInfo> rules)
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


    private bool ProcessRuleConstraints(MethodInfo rule, Box2D context)
    {
        IConstraint[] constraints = rule.GetCustomAttribute<SplitRuleAttribute>()?.Constraints;
        constraints ??= rule.GetCustomAttribute<FillRuleAttribute>()?.Constraints;
        if (constraints == null) { Debug.LogError("rule was not appropiatly marked with attributes"); return false; }
        else {
            for (int i = 0; i < constraints.Length; i++) {
                if (!constraints[i].Constraint(context)) { return false; }
            }
            return true; // all constraints must be accepted to be true
        }
    }


    private List<Type> GetConstraints(Type ruleset)
    {
        Type[] nestedTypes = ruleset.GetNestedTypes(BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Public);
        List<Type> constraints = new();
        foreach (Type type in nestedTypes) {
            if (typeof(IConstraint).IsAssignableFrom(type)) { constraints.Add(type); }
        }

        return constraints;
    }

    private T SeededRandomListSelect<T>(List<T> list, Seed seed)
    {
        System.Random rand = Seed.GetSeededGenerator(seed);
        return list[rand.Next(0, list.Count)];
    }




    [RuleSet]
    public class SquareTiles
    {
        /* how do we define rules, and their graphic interconnections?
        // recursion, and splitting from randomness make a graph ...

        // for squares we want to divide the plane in absolute terms. Halving would work if context is square, but not if rectangular
        // we need absolute rules that will run down the entirity of both axis, forming squares
        // what do do with remainder, if we have a plane that is 10 x 10.5? that .5 will need to do something

        // we can just accept the existence of partial tiles at bounds
        // we then just need to specify the size of squares
        // we more specifically can specify an absolute minimum. The tiles will get as small as they can thats above this bound
        // or ...
        // split rule, X axis
        // A -> B, A. where B is 1 unit wide, A is the rest. A runs into A -> AB. A has a condition on it to split into B if size less than 1
        // B -> C, B where C is 1 unit tall, B is the rest. Same as above, but vertical

        // for now, lets not worry about grouting. We can likley add a rule at the last symbol that represents a square to inset it and create grout
        */

        // X splitting
        [OrginRule]
        [SplitRule('X', 1, typeof(UnitConstraintX))]
        private SplitData[] SplitX(Box2D box) => Split(box, Axis.X, ('Y', 'X', 1f));

        [SplitRule('X', 0)]
        private SplitData[] FinishX(Box2D box) => new SplitData[1] { new() { Box = box, Symbol = 'Y' } };

        // Y splitting
        [SplitRule('Y', 1, typeof(UnitConstraintY))]
        private SplitData[] SplitY(Box2D box) => Split(box, Axis.Y, ('G', 'Y', 1f));

        [SplitRule('Y', 0)]
        private SplitData[] FinishY(Box2D box) => new SplitData[1] { new() { Box = box, Symbol = 'G' } };

        // Grouting
        [SplitRule('G', 0)]
        private SplitData[] Grout(Box2D box) => Inset(box, 0.065f, 0.065f, 't', 'g');
        
        // Fills
        [FillRule('t', 0)]
        private (Mesh, int) Fill_t(Box2D box) => (box.GetPlane(Vector3.up), 0);

        [FillRule('g', 0)]
        private (Mesh, int) Fill_g(Box2D box) => (box.GetPlane(Vector3.up), 1);

        // Constraints
        public class UnitConstraintX : IConstraint
        {
            public bool Constraint(Box2D box) => box.Dimensions.x > 1;
        }
        public class UnitConstraintY : IConstraint
        {
            public bool Constraint(Box2D box) => box.Dimensions.y > 1;
        }

    }

    /*
    [RuleSet]
    public class BrickTiles
    {
        // Get brick row pairs splitting
        //[StartSymbol("Y", "Y >= 2")]

        [SplitRule(true, 'Y', 1, typeof(UnitConstraintY))]
        private SplitData[] SplitX(Box2D box)
        {
            Box2D[] splits = Split(box, Axis.Y, 2);
            return new SplitData[2] {
                new(){ Box = splits[0], Symbol = 'P' },
                new(){ Box = splits[1], Symbol = 'Y' }
            };
        }
        // Get pair of rows, one if offset 50%
        [SplitRule(false, 'P', 1)]
        private SplitData[] SplitRowPair(Box2D box)
        {
            Box2D[] splits = Split(box, Axis.Y, 1);
            return new SplitData[2] {
                new(){ Box = splits[0], Symbol = 'A' },
                new(){ Box = splits[1], Symbol = 'B' }
            };
        }
        // For start of half of rows, create half tile
        [SplitRule(false, 'A', 0)]
        private SplitData[] TileRowStart(Box2D box)
        {
            Box2D[] splits = Split(box, Axis.X, 1);
            return new SplitData[2] {
                new(){ Box = splits[0], Symbol = 'T' },
                new(){ Box = splits[1], Symbol = 'B' }
            };
        }
        // Standard tow march
        [SplitRule(false, 'B', 1, typeof(RowSplit))]
        private SplitData[] TileRowTread(Box2D box)
        {
            Box2D[] splits = Split(box, Axis.X, 2);
            return new SplitData[2] {
                new(){ Box = splits[0], Symbol = 'T' },
                new(){ Box = splits[1], Symbol = 'B' }
            };
        }
        // End of row half tiles
        [SplitRule(false, 'B', 0)]
        private SplitData[] TileRowTreadFinish(Box2D box)
        {
            return new SplitData[1] {
                new(){ Box = box, Symbol = 'T' }
            };
        }
        // Grout tiles
        [SplitRule(false, 'T', 0)]
        private SplitData[] Grout(Box2D box)
        {
            Box2D[] splits = Inset(box, 0.05f, 0.05f);
            return new SplitData[5] {
                new(){ Box = splits[0], Symbol = 't' },
                new(){ Box = splits[1], Symbol = 'g' },
                new(){ Box = splits[2], Symbol = 'g' },
                new(){ Box = splits[3], Symbol = 'g' },
                new(){ Box = splits[4], Symbol = 'g' }
            };
        }
        // Fills
        [FillRule(false, 't', 0)]
        private (Mesh, int) Fill_t(Box2D box) => (box.GetPlane(Vector3.up), 0);
        [FillRule(false, 'g', 0)]
        private (Mesh, int) Fill_g(Box2D box) => (box.GetPlane(Vector3.up), 1);

        // Constraints
        public class UnitConstraintY : IConstraint
        {
            public bool Constraint(Box2D box) => box.Dimensions.y > 2;
        }
        public class RowSplit : IConstraint
        {
            public bool Constraint(Box2D box) => box.Dimensions.x > 2;
        }

    }

    [RuleSet]
    public class ElleryLilac
    {
        // Get brick row pairs splitting
        [SplitRule(true, 'A', 1, typeof(UnitConstraintA))]
        private SplitData[] SplitA(Box2D box)
        {
            Box2D[] splits = Split(box, Axis.X, 7);
            return new SplitData[2] {
                new(){ Box = splits[0], Symbol = '1' },
                new(){ Box = splits[1], Symbol = 'B' }
            };
        }
        [SplitRule(false, 'A', 0)]
        private SplitData[] SplitAEnd(Box2D box)
        {
            return new SplitData[1] {
                new(){ Box = box, Symbol = 'Y' },
            };
        }

        // Get brick row pairs splitting
        [SplitRule(false, 'B', 1, typeof(UnitConstraintB))]
        private SplitData[] SplitB(Box2D box)
        {
            Box2D[] splits = Split(box, Axis.X, 8);
            return new SplitData[2] {
                new(){ Box = splits[0], Symbol = 'Y' },
                new(){ Box = splits[1], Symbol = 'A' }
            };
        }

        [SplitRule(false, '1', 0)]
        private SplitData[] Split1(Box2D box)
        {
            Box2D[] splits = Split(box, Axis.X, 1, 1, 1, 2, 1, 1);
            return new SplitData[7] {
                new(){ Box = splits[0], Symbol = 'Y' },
                new(){ Box = splits[1], Symbol = 'Y' },
                new(){ Box = splits[2], Symbol = 'Y' },
                new(){ Box = splits[3], Symbol = 'Y' },
                new(){ Box = splits[4], Symbol = 'Y' },
                new(){ Box = splits[5], Symbol = 'Y' },
                new(){ Box = splits[6], Symbol = 'Y' }
            };
        }


        [SplitRule(false, 'Y', 1, typeof(UnitConstraintY))]
        private SplitData[] SplitY(Box2D box)
        {
            Box2D[] splits = Split(box, Axis.Y, 1);
            return new SplitData[2] {
                new(){ Box = splits[0], Symbol = 'T' },
                new(){ Box = splits[1], Symbol = 'Y' },
            };
        }
        [SplitRule(false, 'Y', 0)]
        private SplitData[] SplitYFinish(Box2D box)
        {
            return new SplitData[1] {
                new(){ Box = box, Symbol = 'T' },
            };
        }


        // Grout tiles
        [SplitRule(false, 'T', 0)]
        private SplitData[] Grout(Box2D box)
        {
            Box2D[] splits = Inset(box, 0.075f, 0.075f);
            return new SplitData[5] {
                new(){ Box = splits[0], Symbol = 't' },
                new(){ Box = splits[1], Symbol = 'g' },
                new(){ Box = splits[2], Symbol = 'g' },
                new(){ Box = splits[3], Symbol = 'g' },
                new(){ Box = splits[4], Symbol = 'g' }
            };
        }
        // Fills
        [FillRule(false, 't', 0)]
        private (Mesh, int) Fill_t(Box2D box) => (box.GetPlane(Vector3.up), 0);
        [FillRule(false, 'g', 0)]
        private (Mesh, int) Fill_g(Box2D box) => (box.GetPlane(Vector3.up), 1);




        public class UnitConstraintA : IConstraint
        {
            public bool Constraint(Box2D box) => box.Dimensions.x > 8;
        }
        public class UnitConstraintB : IConstraint
        {
            public bool Constraint(Box2D box) => box.Dimensions.x > 7;
        }
        public class UnitConstraintY : IConstraint
        {
            public bool Constraint(Box2D box) => box.Dimensions.y > 1;
        }

    }
    */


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
    public static SplitData[] Split(Box2D box, Axis axis, (char, char, float) split, params (float, char)[] extraSplits)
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
    public static SplitData[] Inset(Box2D box, float xPercent, float yPercent, char symbolCenter, char symbolTop, char symbolRight, char symbolBottom, char symbolLeft)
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

    // useful for simplufying authorship. Often all edges will map to the same symbol, such as a grout fill,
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
    public static SplitData[] Inset(Box2D box, float xPercent, float yPercent, char symbolCenter, char symbolsEdges) => Inset(box, xPercent, yPercent, symbolCenter, symbolsEdges, symbolsEdges, symbolsEdges, symbolsEdges);





    // Core Components
    [AttributeUsage(AttributeTargets.Method, AllowMultiple = true)]
    public class SplitRuleAttribute : Attribute
    {
        public readonly char Symbol;
        public readonly int ConstraintPriority;
        private readonly Type[] _constraintTypes;
        public IConstraint[] Constraints
        {
            get {
                IConstraint[] Constraints = new IConstraint[_constraintTypes.Length];
                for (int i = 0; i < _constraintTypes.Length; i++) {
                    if (typeof(IConstraint).IsAssignableFrom(_constraintTypes[i])) {
                        Constraints[i] = IConstraint.Instantiate(_constraintTypes[i]);
                    }
                    else {
                        Debug.LogError($"Type assigned for constraint index {i} is invalid: it does not inherit from IConstraint");
                    }
                }

                return Constraints;
            }
        }
        public SplitRuleAttribute(char symbol, int constraintPriority, params Type[] constraints)
        {
            Symbol = symbol;
            ConstraintPriority = constraintPriority;
            _constraintTypes = constraints;
        }
    }

    [AttributeUsage(AttributeTargets.Method, AllowMultiple = true)]
    public class FillRuleAttribute : Attribute
    {
        public readonly char Symbol;
        public readonly int ConstraintPriority;
        private readonly Type[] _constraintTypes;
        public IConstraint[] Constraints
        {
            get {
                IConstraint[] Constraints = new IConstraint[_constraintTypes.Length];
                for (int i = 0; i < _constraintTypes.Length; i++) {
                    if (typeof(IConstraint).IsAssignableFrom(_constraintTypes[i])) {
                        Constraints[i] = IConstraint.Instantiate(_constraintTypes[i]);
                    }
                    else {
                        Debug.LogError($"Type assigned for constraint index {i} is invalid: it does not inherit from IConstraint");
                    }
                }

                return Constraints;
            }
        }

        public FillRuleAttribute(char symbol, int constraintPriority, params Type[] constraints)
        {
            Symbol = symbol;
            ConstraintPriority = constraintPriority;
            _constraintTypes = constraints;
        }
    }

    [AttributeUsage(AttributeTargets.Method, AllowMultiple = true)]
    public class OrginRuleAttribute : Attribute { }

    /// <summary>
    /// Attribute that defines a ruleset for generation. Just acts as a class label
    /// </summary>
    [AttributeUsage(AttributeTargets.Class, AllowMultiple = true)]
    public class RuleSetAttribute : Attribute { }

}



/// <summary>
/// Define a constraint. Make sure the constraint class. 
/// All that needs to be done for each one is to fill in the "Constraint" function 
/// Make sure the constraint can be instantiated with no parameters. Either define a parameterless constructor, or define no constructors. 
/// </summary>
public interface IConstraint
{
    public bool Constraint(Box2D box);
    public static IConstraint Instantiate(Type constraint) => (IConstraint)Activator.CreateInstance(constraint);
}





// From previous pass
public struct Box2D
{
    public Vector2 Dimensions;
    public Vector2 Position; //lowest coord of the box

    public Mesh GetPlane(Vector3 planeNormal)
    {
        Vector3 p1 = new(Position.x, 0, Position.y);
        Vector3 p2 = new(Position.x + Dimensions.x, 0, Position.y);
        Vector3 p3 = new(Position.x + Dimensions.x, 0, Position.y + Dimensions.y);
        Vector3 p4 = new(Position.x, 0, Position.y + Dimensions.y);

        return MeshDefenitions.GetPlane(p1, p2, p3, p4, planeNormal);
    }
}

public struct SplitData
{
    public Box2D Box;
    public char Symbol;
}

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

}

public static class Vector2Extensions
{
    public static float GetBoxAxisComponent(this Vector2 v, Axis axis) => (axis == Axis.X) ? v.x : v.y;
    public static void SetBoxAxisComponent(ref this Vector2 v, Axis axis, float value)
    {
        if (axis == Axis.X) { v.x = value; }
        else { v.y = value; }
    }
}


// constraint string processing
public static class ConstraintParser
{
    public static void ParseConstraintString(string constraintString)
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
        // Dimensions: Dx, Dy
        // Position: Px, Py

        // Logic symbols
        // standard comparison symbols can be used. We here are strictly intrested in numeric comparison
        // Symbols: <, >, <=, >=, ==, !=
        
        // Numbers, Parameters
        // hardcoded numbers can be written in directly
        // parameters should be written in such a way as to be convertable to reflections calls. Not important for first draft, circle back

        // string statements can be converted into an anon function that fits the constraints signature pattern

        // Method statements --

        // Methodname should be written out in plain text. It must take in a Box, and return a bool
        // it is worked out with reflection
        // nudge the user about their spelling if it isin't found, this is prone to typos

        */



    }
}

