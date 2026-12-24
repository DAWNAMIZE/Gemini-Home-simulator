using UnityEngine;

/// <summary>
/// Sprite library built from the Raw and SpriteSheets pack. Scene images
/// reference the sliced sub-sprites directly; runtime-built UI reads the
/// sprites from Resources/RawUiLibrary.asset through this component.
/// </summary>
[CreateAssetMenu(menuName = "Survival Chef/Raw UI Library")]
public class RawUiLibrary : ScriptableObject
{
    [Header("Shapes (Extras.png)")]
    public Sprite panel;
    public Sprite panelOutline;
    public Sprite panelSmall;
    public Sprite button;
    public Sprite buttonOutline;
    public Sprite pill;
    public Sprite pillOutline;
    public Sprite bar;
    public Sprite barOutline;
    public Sprite barLine;
    public Sprite circle;
    public Sprite circleSmall;
    public Sprite disc;
    public Sprite discLarge;
    public Sprite ringMedium;
    public Sprite ring;
    public Sprite ringThick;
    public Sprite ringLarge;
    public Sprite star;

    [Header("Icons (White2x.png)")]
    public Sprite arrowUp;
    public Sprite arrowDown;
    public Sprite arrowLeft;
    public Sprite arrowRight;
    public Sprite arrowUpRight;
    public Sprite arrowDownRight;
    public Sprite arrowUpLeft;
    public Sprite arrowDownLeft;
    public Sprite cross;
    public Sprite check;
    public Sprite gamepadPlus;
    public Sprite gamepad;
    public Sprite home;
    public Sprite triangleUp;
    public Sprite triangleDown;
    public Sprite skipNext;
    public Sprite skipPrev;
    public Sprite podium;
    public Sprite num1Circle;
    public Sprite num2Circle;
    public Sprite num3Circle;
    public Sprite letterACircle;
    public Sprite logoutLeft;
    public Sprite logoutRight;
    public Sprite micOld;
    public Sprite mic;
    public Sprite camera;
    public Sprite filmstrip;
    public Sprite bagSmall;
    public Sprite bag;
    public Sprite gear;
    public Sprite squareShadow;
    public Sprite barH;
    public Sprite panelIcon;
    public Sprite share;
    public Sprite glow;
    public Sprite question;
    public Sprite starIcon;
    public Sprite num1;
    public Sprite num2;
    public Sprite num3;
    public Sprite square;
    public Sprite panelWide;
    public Sprite playPrev;
    public Sprite playLeft;
    public Sprite playRight;
    public Sprite letterBCircle;
    public Sprite letterCCircle;
    public Sprite arc;

    private static RawUiLibrary instance;

    public static RawUiLibrary Instance
    {
        get
        {
            if (instance == null)
                instance = Resources.Load<RawUiLibrary>("RawUiLibrary");
            return instance;
        }
    }

    public static Sprite Panel { get { RawUiLibrary l = Instance; return l != null ? l.panel : null; } }
    public static Sprite PanelOutline { get { RawUiLibrary l = Instance; return l != null ? l.panelOutline : null; } }
    public static Sprite PanelSmall { get { RawUiLibrary l = Instance; return l != null ? l.panelSmall : null; } }
    public static Sprite Button { get { RawUiLibrary l = Instance; return l != null ? l.button : null; } }
    public static Sprite ButtonOutline { get { RawUiLibrary l = Instance; return l != null ? l.buttonOutline : null; } }
    public static Sprite Pill { get { RawUiLibrary l = Instance; return l != null ? l.pill : null; } }
    public static Sprite PillOutline { get { RawUiLibrary l = Instance; return l != null ? l.pillOutline : null; } }
    public static Sprite Bar { get { RawUiLibrary l = Instance; return l != null ? l.bar : null; } }
    public static Sprite BarOutline { get { RawUiLibrary l = Instance; return l != null ? l.barOutline : null; } }
    public static Sprite BarLine { get { RawUiLibrary l = Instance; return l != null ? l.barLine : null; } }
    public static Sprite Circle { get { RawUiLibrary l = Instance; return l != null ? l.circle : null; } }
    public static Sprite CircleSmall { get { RawUiLibrary l = Instance; return l != null ? l.circleSmall : null; } }
    public static Sprite Disc { get { RawUiLibrary l = Instance; return l != null ? l.disc : null; } }
    public static Sprite DiscLarge { get { RawUiLibrary l = Instance; return l != null ? l.discLarge : null; } }
    public static Sprite RingMedium { get { RawUiLibrary l = Instance; return l != null ? l.ringMedium : null; } }
    public static Sprite Ring { get { RawUiLibrary l = Instance; return l != null ? l.ring : null; } }
    public static Sprite RingThick { get { RawUiLibrary l = Instance; return l != null ? l.ringThick : null; } }
    public static Sprite RingLarge { get { RawUiLibrary l = Instance; return l != null ? l.ringLarge : null; } }
    public static Sprite Star { get { RawUiLibrary l = Instance; return l != null ? l.star : null; } }

    public static Sprite ArrowUp { get { RawUiLibrary l = Instance; return l != null ? l.arrowUp : null; } }
    public static Sprite ArrowDown { get { RawUiLibrary l = Instance; return l != null ? l.arrowDown : null; } }
    public static Sprite ArrowLeft { get { RawUiLibrary l = Instance; return l != null ? l.arrowLeft : null; } }
    public static Sprite ArrowRight { get { RawUiLibrary l = Instance; return l != null ? l.arrowRight : null; } }
    public static Sprite Cross { get { RawUiLibrary l = Instance; return l != null ? l.cross : null; } }
    public static Sprite Check { get { RawUiLibrary l = Instance; return l != null ? l.check : null; } }
    public static Sprite Gear { get { RawUiLibrary l = Instance; return l != null ? l.gear : null; } }
    public static Sprite Home { get { RawUiLibrary l = Instance; return l != null ? l.home : null; } }
    public static Sprite Camera { get { RawUiLibrary l = Instance; return l != null ? l.camera : null; } }
    public static Sprite Filmstrip { get { RawUiLibrary l = Instance; return l != null ? l.filmstrip : null; } }
    public static Sprite Bag { get { RawUiLibrary l = Instance; return l != null ? l.bag : null; } }
    public static Sprite Share { get { RawUiLibrary l = Instance; return l != null ? l.share : null; } }
    public static Sprite Question { get { RawUiLibrary l = Instance; return l != null ? l.question : null; } }
    public static Sprite StarIcon { get { RawUiLibrary l = Instance; return l != null ? l.starIcon : null; } }
    public static Sprite Glow { get { RawUiLibrary l = Instance; return l != null ? l.glow : null; } }
    public static Sprite Arc { get { RawUiLibrary l = Instance; return l != null ? l.arc : null; } }
    public static Sprite PlayLeft { get { RawUiLibrary l = Instance; return l != null ? l.playLeft : null; } }
    public static Sprite PlayRight { get { RawUiLibrary l = Instance; return l != null ? l.playRight : null; } }
    public static Sprite Mic { get { RawUiLibrary l = Instance; return l != null ? l.mic : null; } }
    public static Sprite Square { get { RawUiLibrary l = Instance; return l != null ? l.square : null; } }
    public static Sprite SquareShadow { get { RawUiLibrary l = Instance; return l != null ? l.squareShadow : null; } }
    public static Sprite PanelIcon { get { RawUiLibrary l = Instance; return l != null ? l.panelIcon : null; } }
    public static Sprite Fill { get { RawUiLibrary l = Instance; return l != null ? l.panelSmall : null; } }
}
