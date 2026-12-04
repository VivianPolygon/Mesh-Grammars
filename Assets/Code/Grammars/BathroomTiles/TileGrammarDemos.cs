// Unity
using UnityEngine;
using UnityEngine.Animations;

public class SquareTiles: Ruleset
{
    // X splitting
    [SplitRule("X", 1, "Dim.X > 1")]
    private SplitData[] SplitX(Box2D box) => Split(box, Axis.X, ("Y", "X", 1f));

    [SplitRule("X")]
    private SplitData[] FinishX(Box2D box) => SymbolTransfer(box, "Y");

    // Y splitting
    [SplitRule("Y", 1, "ConstraintFunctionY")]
    private SplitData[] SplitY(Box2D box) => Split(box, Axis.Y, ("Grout", "Y", 1f));

    [SplitRule("Y")]
    private SplitData[] FinishY(Box2D box) => SymbolTransfer(box, "Grout");

    // Grouting
    [SplitRule("Grout")]
    private SplitData[] Grout(Box2D box) => Inset(box, 0.065f, 0.065f, "tile fill", "grout fill");

    // Fills
    [FillRule("tile fill")]
    private (Mesh, int) Fill_tile(Box2D box) => (box.GetPlane(Vector3.up), 0);

    [FillRule("grout fill")]
    private (Mesh, int) Fill_grout(Box2D box) => (box.GetPlane(Vector3.up), 1);

    // function constraint example
    private bool ConstraintFunctionY(Box2D box) => box.Dimensions.y > 1;

}

public class BrickTiles : Ruleset
{
    // Get brick row pairs splitting
    //[StartSymbol("Y", "Y >= 2")]

    [SplitRule("Y", 1, " Dim.y > 2")]
    private SplitData[] SplitX(Box2D box) => Split(box, Axis.Y, ("P", "Y", 2f));

    // Get pair of rows, one if offset 50%
    [SplitRule("P", 1)]
    private SplitData[] SplitRowPair(Box2D box) => Split(box, Axis.Y, ("A", "B", 1f));

    // For start of half of rows, create half tile
    [SplitRule("A")]
    private SplitData[] TileRowStart(Box2D box) => Split(box, Axis.X, ("T", "B", 1f));

    // Standard tow march
    [SplitRule("B", 1, "Dim.x > 2")]
    private SplitData[] TileRowTread(Box2D box) => Split(box, Axis.X, ("T", "B", 2f));

    // End of row half tiles
    [SplitRule("B")]
    private SplitData[] TileRowTreadFinish(Box2D box) => SymbolTransfer(box, "T");

    // Grout tiles
    [SplitRule("T")]
    private SplitData[] Grout(Box2D box) => Inset(box, 0.05f, "t", "g");

    // Fills
    [FillRule("t")]
    private (Mesh, int) Fill_t(Box2D box) => (box.GetPlane(Vector3.up), 0);
    [FillRule("g")]
    private (Mesh, int) Fill_g(Box2D box) => (box.GetPlane(Vector3.up), 1);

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