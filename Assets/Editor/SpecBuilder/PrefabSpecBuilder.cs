/*
 * PREFAB SPEC BUILDER
 *
 * Turns a prefab spec (a JSON file) into a prefab. It can also place instances
 * in a scene, connect them to fields of a station component, show sample content
 * in edit mode and save a screenshot outside the project.
 *
 * The builder is game-neutral. It names no game view and no game type. It finds
 * components by their type name, and it asks views to show their own sample
 * content through the interface ISampleView. Its only UX building blocks are
 * ISampleView (with SampleRequest and SampleValue), TextKeyView (text elements)
 * and UiParts (canvas, image, button, event system).
 *
 * THE PROJECT (IBuilderProject, BuilderProject.cs)
 *   Everything the builder needs to know about the game comes from the project's
 *   one class that implements IBuilderProject: the project's namespace, the
 *   screenshot folder, the class with the color names, the prefab that holds the
 *   anchors, the highest bay number, the files a screenshot depends on, what a
 *   sample dialog and a sample value may be, and loading the sample data and the
 *   texts. A project without one gets neutral defaults (BuilderProject.None).
 *
 * HOW TO RUN
 *   PrefabSpecBuilder.BuildAll()          builds every *.spec.json under Assets/
 *                                         (Unity batch mode:
 *                                         -executeMethod GoodEnoughRepairs.EditorTools.PrefabSpecBuilder.BuildAll)
 *   PrefabSpecBuilder.BuildSpecAt(path)   builds one spec file from the given path.
 *                                         The path may be a changed copy of a spec.
 *   PrefabSpecBuilder.Build(specPath)     the same as BuildSpecAt (kept for old callers)
 *
 * BUILD ORDER (BuildAll)
 *   Specs are taken in path order. Before a spec is built, the specs that make
 *   the prefab files it depends on are built first: the prefabs its links point
 *   at (targetPrefab), the prefabs it places as instances (instances[].prefab)
 *   and the base prefab of a variant (basePrefab). A base is always built before
 *   its variants, also when the variant's spec path sorts first. A loop through
 *   basePrefab stops the build like any other loop, and a base that no spec makes
 *   and whose file is missing stops the build with a message that names the spec.
 *   Each spec is built once. A spec with no such dependency keeps its path
 *   position. The order is found by OrderSpecFiles: a depth-first walk over the
 *   specs in path order, where every spec first walks the makers of the prefabs
 *   it depends on.
 *   A loop between specs stops the build and the message lists the loop.
 *   Two specs that make the same prefab stop the build too. A dependency on a
 *   prefab that no spec makes is allowed when the file exists, and stops the build
 *   when the file is missing.
 *
 * Game data is loaded by the project (IBuilderProject.BeginSamples), only for
 * screenshots.
 *
 * OUTPUT
 *   "MADE: <path>" for every sprite PNG, prefab and scene handled, "UNCHANGED:
 *   <path>" when a prefab or scene needed no change (its file is not written),
 *   "SCREENSHOT: <absolute path>" for every screenshot. After each spec one line:
 *     "BUILT: <spec path> (screenshot taken)"
 *     "BUILT: <spec path> (no screenshot)"
 *     "SKIPPED (unchanged): <spec path>"
 *   A bad spec stops the build with an error that names the spec file. A half
 *   prefab is never saved. Every build reads the spec from disk and refreshes the
 *   asset database first.
 *
 * SCREENSHOTS ONLY WHEN NEEDED
 *   A spec with a screenshot is photographed when it changed, when no earlier
 *   shot exists in the project's shot folder (IBuilderProject.ShotFolder, in the
 *   system temp folder, outside the project), or when a file the picture depends
 *   on is newer than the earlier shot: a data file of the project, the builder's
 *   own source, the scene file, or a prefab or view script of the project
 *   (IBuilderProject.DataFiles and ViewFiles).
 *   This way a change in another spec that shares the scene also gives a new
 *   picture. Nothing is stored in the project for this, so an unchanged build
 *   leaves no Git diff. To photograph everything again, delete the shot
 *   folder in the system temp folder. The decision is
 *   ScreenshotDecision.ShouldPhotograph; the file list is ShotDependencies.
 *   This only decides when a shot is taken. It never changes a spec or game data.
 *
 * UNCHANGED BUILD WRITES NOTHING
 *   A prefab is saved only when the patch really changed it. The scene is saved
 *   only when an instance or a station field changed. A sprite is re-imported only
 *   when an import setting differs.
 *
 * UPDATE, NOT REBUILD
 *   - A missing prefab is built from scratch. An existing prefab is opened and
 *     compared with the spec. Objects are matched by their name path from the
 *     root, for example "Slot1/Slot1_Fill". Only differing properties are set.
 *     Objects that stay keep their identity.
 *   - An object new in the spec is added alone. An object the spec does not list
 *     is removed alone. A rename or a move counts as remove and add. Child order
 *     follows the spec order: first the objects, then the instances.
 *   - Links are set when they differ. A link dropped from the spec is not cleared
 *     unless its target object is removed.
 *   - In the scene, the instance with the right name that is an instance of the
 *     prefab is kept: only position, scale and station fields are set when they
 *     differ. A missing instance is added. An instance the spec no longer lists
 *     is removed alone. The scene file must exist (the builder never creates scenes).
 *
 * PREFAB VARIANTS (basePrefab)
 *   A spec with "basePrefab" makes its prefab as a real Unity prefab variant of
 *   that prefab. The variant keeps the link to its base: a change to the base
 *   shows in the variant wherever the variant did not change that value. The
 *   variant's own values are saved as overrides (also a value equal to the
 *   base's), so they stay when the base changes.
 *   - "changes" lists the variant's own changes, in the same format as
 *     instances[].changes (kind text, sprite, color, position or field). The
 *     object is a name path inside the base; empty means the base's root. The
 *     root's position is not changed. "sprites" holds the sprite keys they use.
 *   - root.name is the name of the variant's root.
 *   - A variant spec has no objects, instances or links: they are not supported.
 *     "changes" without "basePrefab" stops the build.
 *   - A change removed from the spec gives that value back to the base.
 *   - A prefab that already exists at prefabPath must be a variant of the same
 *     base, or the build stops and the file is not touched.
 *   - A rebuild with an unchanged spec writes nothing: the saved variant is patched
 *     and compared before and after, and it is saved only when something changed.
 *   - "scene" works as for any spec.
 *
 * COMPONENT RULES (GENERIC)
 *   - A component named in "components" is found by its type name in the
 *     project's assemblies: a type in the project's namespace
 *     (IBuilderProject.ProjectNamespace) wins, then any other Unity component
 *     type with that name. An unknown name,
 *     or a name that is not a component, stops the build.
 *   - Project components (types in the project's namespace) that are on an object
 *     but not listed in its "components" are removed. A TextKeyView is kept when
 *     the object has a "textKey". SpriteRenderer, text (TextMesh, TextMeshPro) and
 *     anything outside the project's namespace are not touched by this rule, except
 *     that a SpriteRenderer is removed when there is no "sprite" and it is not listed.
 *   - Three names are built through UiParts: "Canvas" (a world-space canvas with a
 *     raycaster at the object's sortingOrder), "Image" (a see-through image that
 *     blocks clicks, size 1 unit times the object's scale, under a "Canvas") and
 *     "Button" (a see-through button, same size rule). They are added when
 *     missing and never removed, so remove the object instead.
 *   - When the prefab in the scene has a canvas, the builder adds an event system
 *     (Input System UI module) if the scene has none.
 *
 * SPEC FILE RULES
 *   - File name ends with ".spec.json", anywhere under Assets/.
 *   - JSON that Unity's JsonUtility can read: objects and arrays, no dictionaries.
 *   - Leave a field out to get its default. Text defaults to "", numbers to 0,
 *     flags to false.
 *   - Object names must not contain "/".
 *   - Colors are text: "#RRGGBB", "#RRGGBBAA", or the name of a color field of
 *     the project's color class (IBuilderProject.ColorNames, any letter case,
 *     for example "track"). No color means white. A name that is not a color
 *     field of that class stops the build.
 *
 * SPEC FIELDS
 *   prefabPath    (required) where the prefab is written, ending in ".prefab"
 *   basePrefab    optional: the prefab this one is a variant of (see PREFAB VARIANTS)
 *   changes[]     with basePrefab: the variant's own changes (see PREFAB VARIANTS)
 *   sprites[]     sprite files used by the objects (and by instance changes):
 *       key            name the objects use to point at it (required)
 *       path           PNG path under Assets/ (required). A missing file gets a
 *                      white 4x4 placeholder. The import settings are set either way.
 *       pivotX, pivotY pivot in 0-1 (default 0 and 0, so write both)
 *       pixelsPerUnit  pixels per world unit (required, more than 0)
 *   root          (required) the top object. Same fields as an object, no "parent".
 *   objects[]     children, in order. A parent must come before its children:
 *       name           unique name in this spec (required)
 *       parent         name of the parent object; empty means the root
 *       hidden         true saves the object inactive. Default false.
 *       sprite         a sprite key from "sprites"; adds a SpriteRenderer
 *       color          SpriteRenderer color (only with "sprite")
 *       sortingOrder   SpriteRenderer sorting order, also for a text element and
 *                      for a "Canvas"
 *       posX, posY, posZ        local position
 *       scaleX, scaleY, scaleZ  local scale; 0 or left out means 1
 *       components[]   components to attach, by type name (see COMPONENT RULES)
 *       textKey        key of a project text. Makes the object a text element: a
 *                      TextMesh with a built-in font and a TextKeyView that
 *                      fills it from the key. Keep the scale at 1 (use textSize).
 *       textMeshPro    true makes the object a TextMeshPro text (the MeshRenderer
 *                      component, not the Canvas one) with the project's default
 *                      TMP font (TMP Settings, from the TMP Essential Resources)
 *                      and word wrap on. It needs textWidth and textHeight. It
 *                      takes no textKey and gets no TextKeyView: a view script
 *                      writes its text from code. A TextMesh or TextKeyView on
 *                      the object is removed.
 *       textWidth, textHeight   size of the TextMeshPro box in prefab units
 *                      (more than 0, only with textMeshPro). Long text wraps
 *                      inside the width.
 *       textSize       text height in prefab units; 0 or left out means 0.3
 *                      (TextMesh and TextMeshPro)
 *       textColor      color of the text (same rules as "color")
 *       textAlign      "left", "center" or "right". Empty means "center".
 *   instances[]   other prefabs placed as children. Each one is a real prefab
 *                 instance (PrefabUtility), not a copy, so a change to the inner
 *                 prefab shows in this one. Optional:
 *       name           name of the instance object (required). It shares one
 *                      namespace with the object names: unique in this spec, no "/".
 *       parent         name of the parent object; empty means the root. An
 *                      instance cannot be a parent.
 *       prefab         (required) path of the inner prefab under Assets/, ending
 *                      in ".prefab". The file must exist when this spec is built;
 *                      BuildAll builds the spec that makes it first (see BUILD
 *                      ORDER). A prefab cannot contain an instance of itself.
 *       hidden         true saves the instance inactive. Default false.
 *       posX, posY, posZ        local position
 *       scaleX, scaleY, scaleZ  local scale; 0 or left out means 1
 *       changes[]      optional. Changes to objects inside the inner prefab, made
 *                      as real prefab instance overrides: a value the instance
 *                      does not change follows the inner prefab, a value it
 *                      changes stays when the inner prefab changes. A color or a
 *                      position is overridden in every part (r, g, b, a or x, y,
 *                      z), so none of its parts follows the inner prefab. Each entry:
 *           object     name path of the object inside the inner prefab, for
 *                      example "Child/Label". Empty means the inner root.
 *           kind       "text", "sprite", "color", "position" or "field"
 *           component  for "field": type name of the component (required).
 *                      For "text": optional type name of the text component.
 *                      Not used by the other kinds.
 *           field      for "field": the serialized field name (required)
 *           value      the new value, as text:
 *                        text      the text itself. Goes to a TextMeshPro text
 *                                  (or a TextMesh when there is none). It has no
 *                                  effect on an object whose text a script writes
 *                                  at runtime (for example a text element that
 *                                  fills itself from a key): the script wins.
 *                        sprite    a sprite key from this spec's "sprites"; the
 *                                  object needs a SpriteRenderer
 *                        color     same rules as "color"; goes to the object's
 *                                  SpriteRenderer, else its TextMeshPro, else its
 *                                  TextMesh
 *                        position  "x,y,z", the local position (not for the inner
 *                                  root: use posX, posY, posZ of the instance)
 *                        field     a number, true or false, text, an enum name,
 *                                  a color (same rules as "color") or "x,y,z"
 *                                  for a Vector3 field. A field that points at
 *                                  another object or asset is not supported.
 *                      The spec is the only source of truth for the values on
 *                      the components inside the instance: every overridden
 *                      component value inside the instance that the spec does
 *                      not list is reverted on build (the instance's own name,
 *                      position, scale and active state are kept). Objects or
 *                      components added to or removed from the instance, and the
 *                      inner objects' own active state or name, are not touched.
 *                      Removing an entry reverts that value to the inner
 *                      prefab's. The same object,
 *                      kind, component and field twice stops the build. An
 *                      unknown object, component, field, sprite key, color or
 *                      number stops the build.
 *                      Do not use the keys name, posX, posY, scaleX or scaleY
 *                      inside changes[]: Save layout finds those by text search.
 *                      The children that come from the inner prefab are not
 *                      listed in this spec and are never removed by it.
 *   links[]       sets a reference field on a component to another object, or
 *                 to a prefab file. "owner" and "target" name an object of this
 *                 spec, or an object inside an instance as "<instance name>/<name
 *                 path inside the inner prefab>", for example "Inner/Child".
 *                 The part before the first "/" may be any object or instance of
 *                 this spec, so "Parent/Child" also finds the child of an
 *                 ordinary object of this spec. A name that is itself in the
 *                 spec is matched first:
 *       owner          name of the object that holds the component
 *       component      type name of the component ("Transform" is the transform)
 *       field          the serialized field name
 *       index          -1 for a single field (default is 0, so write -1); 0 or
 *                      more for an element of an array field (it grows if needed)
 *       subField       optional, only with index 0 or more, for arrays of small
 *                      records: the field inside the record
 *       target         name of the object to point at (not used with targetPrefab)
 *       targetPrefab   optional. Path of a prefab file under Assets/ (ending in
 *                      ".prefab") to point at instead of an object of this spec.
 *                      The field then holds the prefab asset itself (for a field of
 *                      type GameObject) or a component on the prefab's root.
 *                      When another spec makes that prefab, BuildAll builds that
 *                      spec first (see BUILD ORDER). A missing prefab file stops
 *                      the build.
 *       targetType     what to point at on the target: "GameObject", "Transform",
 *                      "SpriteRenderer", "TextKeyView", "Button" or the type name
 *                      of any other component (for example "TextMesh" or
 *                      "TextMeshPro"). With targetPrefab, empty means the prefab's
 *                      GameObject.
 *   scene         optional. Leave it out to only build the prefab.
 *       path           scene file. It must exist.
 *       station_component  type name of the station component: the component in
 *                      the scene that has the fields named by "stationField".
 *                      Needed with any stationField and with anchors. It is
 *                      found in the scene by its type name (hidden objects too);
 *                      the builder adds an object with it when the scene has none.
 *       stationField   name of the field of the station component that gets this
 *                      instance. The field decides what it gets: a field of type
 *                      GameObject gets the instance's object; a field of any
 *                      other component type gets the component of that type on
 *                      the instance's root (it must exist). The field is set
 *                      through SerializedObject, only when it differs. Empty
 *                      means do not connect. A field that does not exist stops the
 *                      build. The builder has no default field name. Not used
 *                      when "bays" is given.
 *       Placement, option A: fit into a screen rectangle
 *         refWidth, refHeight   reference screen size in pixels, for example 1280, 720.
 *                      The camera aspect is set to refWidth / refHeight first.
 *         rectX, rectY, rectW, rectH   the rectangle in reference pixels (top
 *                      left is 0,0). The instance is scaled so that
 *                      "contentHeight" prefab units fill the rectangle's height,
 *                      then moved so its content is centered on the rectangle.
 *                      Views on the root are asked to center through
 *                      ISampleView.CenterOn; a prefab with none has its origin
 *                      put at the rectangle's center.
 *         contentHeight   height of the prefab's content in prefab units
 *         offsetY         vertical shift in prefab units, after scaling and centering
 *       Placement, option A for several bays: "bays" (see BAYS below).
 *       Placement, option B (used when rectW is 0 and there is no "bays"): worldX,
 *                      worldY, worldScale (0 means 1). The prefab origin goes there.
 *       screenshot     file name of the screenshot, for example "shot.png". Empty
 *                      means no screenshot. Saved in the system temp folder under
 *                      the project's shot folder. A prefab whose root has no
 *                      ISampleView cannot have a screenshot: leave it out.
 *       sampleDialog   optional text, passed as is to every view's ShowSample (empty
 *                      when left out). It is the views' business what it means; the
 *                      project says which texts are allowed
 *                      (IBuilderProject.CheckSampleDialog).
 *       sampleConditions[]   optional. Named sample values for the shot:
 *           part           the value's name (required, each name once)
 *           condition      a whole number
 *                      The project says which names and numbers are allowed
 *                      (IBuilderProject.CheckSampleValue); a bad one stops the
 *                      build. The builder passes them in spec order as SampleValue.
 *
 * SAMPLES (ISampleView)
 *   Before a shot, the project loads its sample data and texts
 *   (IBuilderProject.BeginSamples), the builder refreshes every text element
 *   (TextKeyView, hidden ones too) in the scene, then calls ShowSample on every
 *   ISampleView in the scene, in name order, without knowing any view type. Each
 *   call gets a SampleRequest: its own seed (the view makes its own fresh sample
 *   from it), whether the view is a subject, the dialog text and the values.
 *   - The subjects are the ISampleView components on the root of the prefab being
 *     photographed. Their seed is 1 and they are called last, so a subject can
 *     rebind other views. Every other view gets seed 2, 3 and so on, in name order.
 *   - ISampleView.ShowSample decides what a view shows. All of this is done after
 *     the scene is saved, and the scene is loaded again from disk afterwards, so
 *     the shown state is not saved.
 *   The call order and the arguments are in PrefabSpecBuilder.ShowSamples.
 *
 * BAYS: SEVERAL INSTANCES OF ONE PREFAB (scene.bays)
 *   "bays" is an array with one entry per bay the spec places. Each entry:
 *       bay            bay number from 1 (required, each once), at most the
 *                      project's IBuilderProject.MaxBays when that is more than 0
 *       anchor         optional. Name of an anchor object inside the anchor root
 *                      instance in the scene (see ANCHORS).
 *       rectX, rectY, rectW, rectH   the bay's rectangle in reference pixels
 *                      (more than 0, needed when there is no anchor). Needs
 *                      refWidth, refHeight and contentHeight in the scene block.
 *       stationField   optional, as above. Empty means not connected.
 *       station_component   optional. Overrides the scene's station component
 *                      for this entry.
 *   Instance names in the scene: "<root name>_Bay1", "_Bay2", "_Bay3". Running the
 *   spec again updates them in place. A bay no longer listed has its instance removed.
 *   Example:
 *     "scene": { "path": "Assets/Scenes/Main.unity", "station_component": "MyStation",
 *       "refWidth": 1280, "refHeight": 720, "contentHeight": 3.4, "offsetY": -0.65,
 *       "bays": [
 *         { "bay": 1, "stationField": "leftSlot", "rectX": 20, "rectY": 20, "rectW": 260, "rectH": 150 },
 *         { "bay": 2, "stationField": "midSlot", "rectX": 296, "rectY": 20, "rectW": 260, "rectH": 150 } ] }
 *
 * ANCHORS: PLACE AN INSTANCE AT A NAMED OBJECT (scene.bays[].anchor)
 *   { "bay": 1, "anchor": "Bay1" } places the instance at the object named Bay1
 *   inside the anchor root instance in the scene. The anchor marks the center of the
 *   content. The instance gets the anchor's world scale and is centered on the
 *   anchor's world position (ISampleView.CenterOn). An anchor wins over a
 *   rectangle. A prefab with no ISampleView gets the anchor's position and scale.
 *   - The anchor root instance is the instance of the project's anchor root prefab
 *     (IBuilderProject.AnchorRootPrefab) in the scene, found by its source prefab
 *     wherever it sits, except inside another prefab instance (only an outermost
 *     instance root counts, see FindPrefabInstance). If the scene has none, the
 *     builder adds one as a child of the station component's object. With more
 *     than one, the first is used and a warning is logged. The builder never
 *     removes, moves or overrides that instance, and never edits the prefab. A
 *     project with no anchor root prefab cannot use anchors.
 *   - Anchors are looked up before anything is changed (read only). A missing
 *     anchor, or a scene with no station component and no anchor root instance, stops
 *     the build with an error that names the spec, the bay and the anchor, and
 *     nothing is saved.
 *   - Moving an anchor and building again moves only that instance. A build with
 *     no change leaves the scene file as it is.
 */

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace GoodEnoughRepairs.EditorTools
{
    [Serializable]
    public class SpecSprite
    {
        public string key;
        public string path;
        public float pivotX;
        public float pivotY;
        public float pixelsPerUnit;
    }

    [Serializable]
    public class SpecObject
    {
        public string name;
        public string parent;
        public bool hidden;
        public string sprite;
        public string color;
        public int sortingOrder;
        public float posX;
        public float posY;
        public float posZ;
        public float scaleX;
        public float scaleY;
        public float scaleZ;
        public string[] components;
        public string textKey;
        public bool textMeshPro;
        public float textWidth;
        public float textHeight;
        public float textSize;
        public string textColor;
        public string textAlign;
    }

    /// <summary>
    /// One change to an object inside the inner prefab of an instance, made as a
    /// prefab instance override. The keys avoid name, posX, posY, scaleX and scaleY.
    /// </summary>
    [Serializable]
    public class SpecInstanceChange
    {
        public string @object;
        public string kind;
        public string component;
        public string field;
        public string value;
    }

    /// <summary>Another prefab placed as a child of the prefab a spec makes.</summary>
    [Serializable]
    public class SpecInstance
    {
        public string name;
        public string parent;
        public string prefab;
        public bool hidden;
        public float posX;
        public float posY;
        public float posZ;
        public float scaleX;
        public float scaleY;
        public float scaleZ;
        public SpecInstanceChange[] changes;
    }

    [Serializable]
    public class SpecLink
    {
        public string owner;
        public string component;
        public string field;
        public int index;
        public string subField;
        public string target;
        public string targetPrefab;
        public string targetType;
    }

    [Serializable]
    public class SpecPartCondition
    {
        public string part;
        public int condition;
    }

    [Serializable]
    public class SpecBay
    {
        public int bay;
        public string stationField;
        public string station_component;
        public string anchor;
        public float rectX;
        public float rectY;
        public float rectW;
        public float rectH;
    }

    [Serializable]
    public class SpecScene
    {
        public string path;
        public string station_component;
        public string stationField;
        public float refWidth;
        public float refHeight;
        public float rectX;
        public float rectY;
        public float rectW;
        public float rectH;
        public float contentHeight;
        public float offsetY;
        public float worldX;
        public float worldY;
        public float worldScale;
        public string screenshot;
        public string sampleDialog;
        public SpecPartCondition[] sampleConditions;
        public SpecBay[] bays;
    }

    [Serializable]
    public class PrefabSpec
    {
        public string prefabPath;
        public SpecSprite[] sprites;
        public SpecObject root;
        public SpecObject[] objects;
        public SpecInstance[] instances;
        public SpecLink[] links;
        public string basePrefab;
        public SpecInstanceChange[] changes;
        public SpecScene scene;
    }

    /// <summary>
    /// The decision "take a screenshot of this spec or not". Plain logic, no scene
    /// and no files, so it can be tested alone.
    /// </summary>
    public static class ScreenshotDecision
    {
        /// <summary>
        /// True when the spec asks for a screenshot and it is changed or has no
        /// earlier shot to look at.
        /// </summary>
        public static bool ShouldPhotograph(bool screenshotRequested, bool changed, bool earlierShotExists)
        {
            if (!screenshotRequested) return false;
            return changed || !earlierShotExists;
        }

        /// <summary>The one plain line printed for a spec after it was handled.</summary>
        public static string BuildLine(string specPath, bool changed, bool photographed)
        {
            if (photographed) return "BUILT: " + specPath + " (screenshot taken)";
            if (changed) return "BUILT: " + specPath + " (no screenshot)";
            return "SKIPPED (unchanged): " + specPath;
        }
    }

    /// <summary>
    /// Builds prefabs from JSON specs. The format and the generic rules are in the
    /// comment at the top of this file. The builder knows no game view: components
    /// are found by type name, and samples come from ISampleView.
    /// </summary>
    public static class PrefabSpecBuilder
    {
        private const string SpecSuffix = ".spec.json";
        private const string BaySuffix = "_Bay";
        private const float DefaultTextSize = 0.3f;
        private const float NearLimit = 0.0001f;

        private static readonly string[] ChangeKinds = { "text", "sprite", "color", "position", "field" };

        private static IBuilderProject Project
        {
            get { return BuilderProject.Current; }
        }

        // The project's anchor root prefab; stops the build when the project has none.
        private static string AnchorRoot(string specPath)
        {
            string path = Project.AnchorRootPrefab;
            if (string.IsNullOrEmpty(path))
            {
                throw Fail(specPath, "anchors need an anchor root prefab, and the project names none " +
                    "(IBuilderProject.AnchorRootPrefab)");
            }
            return path;
        }

        // TextMesh: line height in world units is about fontSize * characterSize * 0.1.
        private const int TextFontSize = 64;
        private const float TextSizeDivisor = 6.4f;

        // TextMeshPro (3D): the font scale has a factor 0.1, so the text height in
        // world units is about fontSize * 0.1.
        private const float TmpFontSizePerUnit = 10f;

        private static readonly Dictionary<string, Type> typeCache = new Dictionary<string, Type>();

        /// <summary>Name of the scene instance for a bay entry of a spec.</summary>
        public static string InstanceName(string rootName, int bay)
        {
            return rootName + BaySuffix + bay;
        }

        /// <summary>
        /// Builds every *.spec.json under Assets/. A spec that links to or places a
        /// prefab made by another spec is built after that spec (see BUILD ORDER in
        /// the header comment). Other specs keep path order.
        /// </summary>
        public static void BuildAll()
        {
            AssetDatabase.Refresh();
            string[] files = Directory.GetFiles("Assets", "*" + SpecSuffix, SearchOption.AllDirectories);
            if (files.Length == 0) throw new InvalidOperationException("No " + SpecSuffix + " files found under Assets.");
            for (int i = 0; i < files.Length; i++) files[i] = files[i].Replace('\\', '/');
            string[] ordered = OrderSpecFiles(files);
            for (int i = 0; i < ordered.Length; i++)
            {
                BuildSpecAt(ordered[i]);
            }
        }

        private static string NormalizeAssetPath(string path)
        {
            return string.IsNullOrEmpty(path) ? "" : path.Replace('\\', '/');
        }

        /// <summary>
        /// Gives the order to build the given spec files in. The files are first
        /// sorted by path (ordinal). Then each spec in turn is visited: the specs
        /// that make the prefabs it depends on (link targetPrefab, instance
        /// prefab and the base prefab of a variant) are visited first, then the
        /// spec itself, and each spec is added once. A spec with no dependency
        /// on another spec's prefab keeps its path
        /// position. Throws InvalidOperationException on a loop (the message lists
        /// it, for example "a.spec.json -> b.spec.json -> a.spec.json") and when
        /// two specs make the same prefab. A dependency on a prefab no spec makes is
        /// not checked here: the build stops on it when the file is missing. Reads
        /// files only.
        /// </summary>
        public static string[] OrderSpecFiles(string[] files)
        {
            string[] sorted = (string[])files.Clone();
            Array.Sort(sorted, StringComparer.Ordinal);
            int n = sorted.Length;

            PrefabSpec[] specs = new PrefabSpec[n];
            Dictionary<string, int> makers = new Dictionary<string, int>();
            for (int i = 0; i < n; i++)
            {
                PrefabSpec spec = null;
                try
                {
                    spec = JsonUtility.FromJson<PrefabSpec>(File.ReadAllText(sorted[i]));
                }
                catch (Exception)
                {
                    // A spec that cannot be read is reported when it is built.
                    spec = null;
                }
                specs[i] = spec;
                if (spec == null || string.IsNullOrEmpty(spec.prefabPath)) continue;
                string key = NormalizeAssetPath(spec.prefabPath);
                int other;
                if (makers.TryGetValue(key, out other))
                {
                    throw Fail(sorted[i], "it makes the same prefab as " + sorted[other] + ": " + key);
                }
                makers[key] = i;
            }

            int[] state = new int[n];
            List<int> order = new List<int>();
            List<int> stack = new List<int>();
            for (int i = 0; i < n; i++)
            {
                VisitSpec(i, sorted, specs, makers, state, stack, order);
            }

            string[] result = new string[order.Count];
            for (int i = 0; i < result.Length; i++) result[i] = sorted[order[i]];
            return result;
        }

        // The prefab files a spec needs before it can be built: link targets, instances and
        // the base prefab of a variant.
        private static List<string> DependencyPrefabs(PrefabSpec spec)
        {
            List<string> result = new List<string>();
            if (spec == null) return result;
            if (!string.IsNullOrEmpty(spec.basePrefab)) result.Add(NormalizeAssetPath(spec.basePrefab));
            if (spec.links != null)
            {
                for (int k = 0; k < spec.links.Length; k++)
                {
                    SpecLink link = spec.links[k];
                    if (link == null || string.IsNullOrEmpty(link.targetPrefab)) continue;
                    result.Add(NormalizeAssetPath(link.targetPrefab));
                }
            }
            if (spec.instances != null)
            {
                for (int k = 0; k < spec.instances.Length; k++)
                {
                    SpecInstance inst = spec.instances[k];
                    if (inst == null || string.IsNullOrEmpty(inst.prefab)) continue;
                    result.Add(NormalizeAssetPath(inst.prefab));
                }
            }
            return result;
        }

        // state: 0 not seen, 1 being visited, 2 done.
        private static void VisitSpec(int i, string[] files, PrefabSpec[] specs, Dictionary<string, int> makers,
            int[] state, List<int> stack, List<int> order)
        {
            if (state[i] == 2) return;
            state[i] = 1;
            stack.Add(i);

            List<string> needs = DependencyPrefabs(specs[i]);
            for (int k = 0; k < needs.Count; k++)
            {
                int maker;
                if (!makers.TryGetValue(needs[k], out maker)) continue;
                if (state[maker] == 1)
                {
                    throw Fail(files[i], "specs depend on each other in a loop: " + LoopText(stack, maker, files));
                }
                VisitSpec(maker, files, specs, makers, state, stack, order);
            }

            stack.RemoveAt(stack.Count - 1);
            state[i] = 2;
            order.Add(i);
        }

        // The loop from the first spec in it back to itself, for the message.
        private static string LoopText(List<int> stack, int loopStart, string[] files)
        {
            int from = stack.IndexOf(loopStart);
            if (from < 0) from = 0;
            StringBuilder sb = new StringBuilder();
            for (int j = from; j < stack.Count; j++)
            {
                sb.Append(files[stack[j]]).Append(" -> ");
            }
            sb.Append(files[loopStart]);
            return sb.ToString();
        }

        /// <summary>Builds one spec file. Same as BuildSpecAt.</summary>
        public static void Build(string specPath)
        {
            BuildSpecAt(specPath);
        }

        /// <summary>
        /// Builds one spec from the given spec path (any path, for example a changed
        /// copy of a spec). An existing prefab and scene instances are updated in place.
        /// </summary>
        public static void BuildSpecAt(string specPath)
        {
            if (string.IsNullOrEmpty(specPath) || !File.Exists(specPath))
            {
                throw new InvalidOperationException("Spec file not found: " + specPath);
            }

            // Always read the spec from disk, and pick up changed assets first.
            AssetDatabase.Refresh();
            PrefabSpec spec = JsonUtility.FromJson<PrefabSpec>(File.ReadAllText(specPath));
            if (spec == null) throw Fail(specPath, "the file could not be read as a spec");
            Validate(spec, specPath);

            // Anchors are checked before anything is written: a missing anchor
            // must leave the project as it is.
            CheckSceneAnchors(spec, specPath);

            bool changed = false;
            Dictionary<string, Sprite> sprites = MakeSprites(spec, specPath, ref changed);

            string folder = Path.GetDirectoryName(spec.prefabPath);
            if (!string.IsNullOrEmpty(folder)) Directory.CreateDirectory(folder);

            bool exists = File.Exists(spec.prefabPath) &&
                AssetDatabase.LoadAssetAtPath<GameObject>(spec.prefabPath) != null;
            bool isVariant = !string.IsNullOrEmpty(spec.basePrefab);
            if (isVariant)
            {
                if (BuildVariant(spec, sprites, specPath)) changed = true;
            }
            else if (!exists)
            {
                GameObject root = MakePrefabContent(spec, sprites, specPath);
                try
                {
                    PrefabUtility.SaveAsPrefabAsset(root, spec.prefabPath);
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(root);
                }
                changed = true;
            }
            else
            {
                if (PatchPrefab(spec, sprites, specPath)) changed = true;
            }
            Debug.Log("MADE: " + spec.prefabPath);

            bool photographed = false;
            if (spec.scene != null && !string.IsNullOrEmpty(spec.scene.path))
            {
                PlaceInScene(spec, specPath, ref changed, out photographed);
            }
            Debug.Log(ScreenshotDecision.BuildLine(specPath, changed, photographed));
        }

        private static InvalidOperationException Fail(string specPath, string message)
        {
            return new InvalidOperationException("Spec error in " + specPath + ": " + message);
        }

        // ---- types by name

        /// <summary>True when the type is in the project's namespace (or below it).</summary>
        public static bool IsProjectType(Type type)
        {
            string ns = Project.ProjectNamespace;
            if (type == null || type.Namespace == null || string.IsNullOrEmpty(ns)) return false;
            return type.Namespace == ns || type.Namespace.StartsWith(ns + ".", StringComparison.Ordinal);
        }

        /// <summary>
        /// Finds a component type by its type name in the loaded assemblies. A type
        /// in the project's namespace wins over any other type with that name.
        /// Returns null when there is none.
        /// </summary>
        public static Type FindComponentType(string typeName)
        {
            if (string.IsNullOrEmpty(typeName)) return null;
            Type cached;
            if (typeCache.TryGetValue(typeName, out cached)) return cached;

            Type other = null;
            Type project = null;
            Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
            for (int a = 0; a < assemblies.Length && project == null; a++)
            {
                Type[] types;
                try
                {
                    types = assemblies[a].GetTypes();
                }
                catch (ReflectionTypeLoadException e)
                {
                    types = e.Types;
                }
                catch (Exception)
                {
                    continue;
                }
                for (int i = 0; i < types.Length; i++)
                {
                    Type t = types[i];
                    if (t == null || t.Name != typeName || !typeof(Component).IsAssignableFrom(t)) continue;
                    if (IsProjectType(t))
                    {
                        project = t;
                        break;
                    }
                    if (other == null) other = t;
                }
            }
            Type result = project ?? other;
            if (result != null) typeCache[typeName] = result;
            return result;
        }

        private static string StationTypeName(SpecScene sc)
        {
            if (!string.IsNullOrEmpty(sc.station_component)) return sc.station_component;
            if (sc.bays != null)
            {
                for (int i = 0; i < sc.bays.Length; i++)
                {
                    SpecBay b = sc.bays[i];
                    if (b != null && !string.IsNullOrEmpty(b.station_component)) return b.station_component;
                }
            }
            return "";
        }

        private static string StationTypeFor(SpecScene sc, SpecBay b)
        {
            if (b != null && !string.IsNullOrEmpty(b.station_component)) return b.station_component;
            return sc.station_component ?? "";
        }

        // Finds the station component in the open scene (hidden objects too).
        private static Component FindStation(Type stationType)
        {
            if (stationType == null) return null;
            return UnityEngine.Object.FindFirstObjectByType(stationType, FindObjectsInactive.Include) as Component;
        }

        // ---- anchors

        /// <summary>
        /// Finds an object by name among the descendants of root (hidden ones too).
        /// The root itself is not matched. Returns null when there is none.
        /// </summary>
        public static Transform FindAnchor(Transform root, string anchorName)
        {
            if (root == null || string.IsNullOrEmpty(anchorName)) return null;
            Stack<Transform> todo = new Stack<Transform>();
            for (int i = root.childCount - 1; i >= 0; i--) todo.Push(root.GetChild(i));
            while (todo.Count > 0)
            {
                Transform t = todo.Pop();
                if (t.name == anchorName) return t;
                for (int i = t.childCount - 1; i >= 0; i--) todo.Push(t.GetChild(i));
            }
            return null;
        }

        /// <summary>True when at least one bay of the scene block names an anchor.</summary>
        public static bool AnyAnchor(SpecScene sc)
        {
            if (sc == null || sc.bays == null) return false;
            for (int i = 0; i < sc.bays.Length; i++)
            {
                if (sc.bays[i] != null && !string.IsNullOrEmpty(sc.bays[i].anchor)) return true;
            }
            return false;
        }

        /// <summary>
        /// Finds the anchor of every bay that names one, inside the given anchor
        /// root. Returns bay number to anchor. Throws one clear error that lists
        /// every missing anchor. Changes nothing.
        /// </summary>
        public static Dictionary<int, Transform> ResolveAnchors(Transform stationRoot, SpecBay[] bays,
            string specPath)
        {
            Dictionary<int, Transform> result = new Dictionary<int, Transform>();
            if (bays == null) return result;
            List<string> missing = new List<string>();
            for (int i = 0; i < bays.Length; i++)
            {
                SpecBay b = bays[i];
                if (b == null || string.IsNullOrEmpty(b.anchor)) continue;
                Transform a = FindAnchor(stationRoot, b.anchor);
                if (a == null) missing.Add("bay " + b.bay + " anchor \"" + b.anchor + "\"");
                else result[b.bay] = a;
            }
            if (missing.Count > 0)
            {
                throw Fail(specPath, "not found inside the anchor root instance: " + string.Join(", ", missing.ToArray()) +
                    ". Nothing was changed.");
            }
            return result;
        }

        /// <summary>
        /// Finds the instance of a prefab in the open scene by its source prefab,
        /// wherever it sits in the hierarchy (hidden objects too), but only an
        /// outermost prefab instance root counts: an instance nested inside another
        /// prefab instance is not matched. With more than one, the first by instance
        /// id is returned and count says how many there are. Returns null when there
        /// is none. Reads only.
        /// </summary>
        public static GameObject FindPrefabInstance(string prefabPath, out int count)
        {
            count = 0;
            GameObject first = null;
            GameObject[] all = UnityEngine.Object.FindObjectsByType<GameObject>(
                FindObjectsInactive.Include, FindObjectsSortMode.InstanceID);
            for (int i = 0; i < all.Length; i++)
            {
                GameObject g = all[i];
                if (g == null) continue;
                if (!PrefabUtility.IsOutermostPrefabInstanceRoot(g)) continue;
                if (PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(g) != prefabPath) continue;
                count++;
                if (first == null) first = g;
            }
            return first;
        }

        /// <summary>
        /// Gives the anchor root instance of the open scene (the project's
        /// AnchorRootPrefab). An existing one is returned untouched (added is false).
        /// When there is none, one is added as a child of the given parent (the
        /// station component's object) with the prefab's own values (added is true).
        /// Never touches the prefab asset.
        /// </summary>
        public static GameObject EnsureStationInstance(Transform parent, out bool added)
        {
            added = false;
            string rootPath = AnchorRoot("the project");
            int count;
            GameObject existing = FindPrefabInstance(rootPath, out count);
            if (existing != null)
            {
                if (count > 1)
                {
                    Debug.LogWarning("[Builder] The scene has " + count + " instances of " + rootPath +
                        ". Using the first one. Nothing was removed.");
                }
                return existing;
            }
            if (parent == null) throw Fail(rootPath, "there is no station object to add the anchor root under");

            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(rootPath);
            if (prefab == null) throw Fail(rootPath, "the anchor root prefab could not be loaded");
            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            added = true;
            return instance;
        }

        // Looks up the anchors in the open scene. Adds the anchor root instance under
        // the station component's object when the scene has none (added tells it).
        private static Dictionary<int, Transform> LoadAnchors(SpecScene sc, string specPath, out bool added)
        {
            added = false;
            if (!AnyAnchor(sc)) return new Dictionary<int, Transform>();

            string rootPath = AnchorRoot(specPath);
            int count;
            GameObject instance = FindPrefabInstance(rootPath, out count);
            if (instance == null)
            {
                Component station = FindStation(FindComponentType(StationTypeName(sc)));
                if (station == null)
                {
                    throw Fail(specPath, "the scene " + sc.path + " has no " + StationTypeName(sc) +
                        " object to add the anchor root instance under. Nothing was changed.");
                }
                instance = EnsureStationInstance(station.transform, out added);
            }
            else if (count > 1)
            {
                Debug.LogWarning("[Builder] The scene has " + count + " instances of " + rootPath +
                    ". Using the first one. Nothing was removed.");
            }
            return ResolveAnchors(instance.transform, sc.bays, specPath);
        }

        // Opens the scene (reading only) and checks the anchors, before any write.
        // With no anchor root instance yet, the anchors are checked in the anchor
        // root prefab asset, which is only read.
        private static void CheckSceneAnchors(PrefabSpec spec, string specPath)
        {
            SpecScene sc = spec.scene;
            if (sc == null || string.IsNullOrEmpty(sc.path) || !AnyAnchor(sc)) return;
            if (!File.Exists(sc.path)) throw Fail(specPath, "scene not found: " + sc.path);
            EditorSceneManager.OpenScene(sc.path, OpenSceneMode.Single);

            string rootPath = AnchorRoot(specPath);
            int count;
            GameObject instance = FindPrefabInstance(rootPath, out count);
            if (instance != null)
            {
                ResolveAnchors(instance.transform, sc.bays, specPath);
                return;
            }

            Component station = FindStation(FindComponentType(StationTypeName(sc)));
            if (station == null)
            {
                throw Fail(specPath, "the scene " + sc.path + " has no " + StationTypeName(sc) +
                    " object to add the anchor root instance under. Nothing was changed.");
            }
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(rootPath);
            if (prefab == null) throw Fail(specPath, "the anchor root prefab could not be loaded: " + rootPath);
            ResolveAnchors(prefab.transform, sc.bays, specPath);
        }

        private static bool Near(Vector3 a, Vector3 b)
        {
            return Mathf.Abs(a.x - b.x) <= NearLimit && Mathf.Abs(a.y - b.y) <= NearLimit &&
                Mathf.Abs(a.z - b.z) <= NearLimit;
        }

        /// <summary>
        /// Puts an instance at an anchor: the anchor's world scale, and the content
        /// centered on the anchor's world position (ISampleView.CenterOn). A prefab
        /// with no ISampleView gets the anchor's position. Returns false and leaves
        /// the instance exactly as it was when the result is the same (within a tiny
        /// tolerance), so a build with no change writes nothing.
        /// </summary>
        public static bool PlaceAtAnchor(GameObject instance, Transform anchor)
        {
            Transform t = instance.transform;
            Vector3 oldPos = t.position;
            Vector3 oldScale = t.localScale;

            t.localScale = anchor.lossyScale;
            t.position = anchor.position;
            CenterViews(instance, anchor.position);

            if (Near(t.position, oldPos) && Near(t.localScale, oldScale))
            {
                t.position = oldPos;
                t.localScale = oldScale;
                return false;
            }
            return true;
        }

        private static void CenterViews(GameObject instance, Vector3 point)
        {
            ISampleView[] views = instance.GetComponents<ISampleView>();
            for (int i = 0; i < views.Length; i++) views[i].CenterOn(point);
        }

        private static void Validate(PrefabSpec spec, string specPath)
        {
            if (string.IsNullOrEmpty(spec.prefabPath)) throw Fail(specPath, "prefabPath is missing");
            if (!spec.prefabPath.EndsWith(".prefab", StringComparison.Ordinal))
            {
                throw Fail(specPath, "prefabPath must end with .prefab");
            }
            if (spec.root == null || string.IsNullOrEmpty(spec.root.name)) throw Fail(specPath, "root.name is missing");
            ObjectPaths(spec, specPath);
            ValidateChanges(spec, specPath);
            ValidateVariant(spec, specPath);

            HashSet<string> keys = new HashSet<string>();
            if (spec.sprites != null)
            {
                for (int i = 0; i < spec.sprites.Length; i++)
                {
                    SpecSprite s = spec.sprites[i];
                    if (string.IsNullOrEmpty(s.key)) throw Fail(specPath, "sprites[" + i + "].key is missing");
                    if (string.IsNullOrEmpty(s.path)) throw Fail(specPath, "sprites[" + i + "].path is missing");
                    if (s.pixelsPerUnit <= 0f) throw Fail(specPath, "sprites[" + i + "].pixelsPerUnit must be more than 0");
                    if (!keys.Add(s.key)) throw Fail(specPath, "duplicate sprite key " + s.key);
                }
            }

            if (spec.scene != null)
            {
                SampleValues(spec.scene, specPath);
                string problem = Project.CheckSampleDialog(spec.scene.sampleDialog ?? "");
                if (problem != null) throw Fail(specPath, "scene.sampleDialog " + problem);
                ValidateBays(spec.scene, specPath);
                ValidateStation(spec.scene, specPath);
            }
        }

        // The shape of every instance change: a known kind, the needed fields, no
        // repeated change to the same value, no position on the inner root.
        private static void ValidateChanges(PrefabSpec spec, string specPath)
        {
            if (spec.instances == null) return;
            for (int i = 0; i < spec.instances.Length; i++)
            {
                SpecInstance n = spec.instances[i];
                if (n == null || n.changes == null) continue;
                HashSet<string> seen = new HashSet<string>();
                for (int j = 0; j < n.changes.Length; j++)
                {
                    SpecInstanceChange c = n.changes[j];
                    string where = n.name + ".changes[" + j + "]";
                    if (c == null) throw Fail(specPath, where + " is empty");
                    if (Array.IndexOf(ChangeKinds, c.kind) < 0)
                    {
                        throw Fail(specPath, where + ": kind must be text, sprite, color, position or field");
                    }
                    string obj = c.@object ?? "";
                    if (obj.StartsWith("/", StringComparison.Ordinal) || obj.EndsWith("/", StringComparison.Ordinal))
                    {
                        throw Fail(specPath, where + ": object must not start or end with /");
                    }
                    if (c.kind == "position" && obj.Length == 0)
                    {
                        throw Fail(specPath, where + ": the inner root is moved with posX, posY and posZ of the instance");
                    }
                    if (c.kind == "field" && (string.IsNullOrEmpty(c.component) || string.IsNullOrEmpty(c.field)))
                    {
                        throw Fail(specPath, where + ": a field change needs component and field");
                    }
                    string key = obj + "|" + c.kind;
                    if (c.kind == "field") key += "|" + c.component + "|" + c.field;
                    else if (c.kind == "text") key += "|" + (c.component ?? "");
                    if (!seen.Add(key)) throw Fail(specPath, where + ": the same value is changed twice");
                }
            }
        }

        // Every station field needs a station component name that exists. Anchors
        // need one too.
        private static void ValidateStation(SpecScene sc, string specPath)
        {
            bool hasBays = sc.bays != null && sc.bays.Length > 0;
            if (hasBays)
            {
                for (int i = 0; i < sc.bays.Length; i++)
                {
                    SpecBay b = sc.bays[i];
                    if (b == null || string.IsNullOrEmpty(b.stationField)) continue;
                    RequireStationType(StationTypeFor(sc, b), "scene.bays[" + i + "].stationField", specPath);
                }
                if (AnyAnchor(sc)) RequireStationType(StationTypeName(sc), "scene.bays anchors", specPath);
            }
            else if (!string.IsNullOrEmpty(sc.stationField))
            {
                RequireStationType(sc.station_component, "scene.stationField", specPath);
            }
        }

        private static void RequireStationType(string typeName, string where, string specPath)
        {
            if (string.IsNullOrEmpty(typeName))
            {
                throw Fail(specPath, where + " needs \"station_component\" (the type name of the station component)");
            }
            if (FindComponentType(typeName) == null)
            {
                throw Fail(specPath, where + ": no component type named " + typeName);
            }
        }

        // Name path of every object and instance in the spec, from the root: the root
        // is "", a child of the root is "Name", a grandchild is "Parent/Name". Stops
        // the build on a missing or repeated name, or a parent that is unknown or
        // comes later. Instances come after the objects and cannot be parents.
        private static Dictionary<string, string> ObjectPaths(PrefabSpec spec, string specPath)
        {
            Dictionary<string, string> paths = new Dictionary<string, string>();
            paths[spec.root.name] = "";
            if (spec.objects != null)
            {
                for (int i = 0; i < spec.objects.Length; i++)
                {
                    SpecObject o = spec.objects[i];
                    if (o == null || string.IsNullOrEmpty(o.name)) throw Fail(specPath, "objects[" + i + "].name is missing");
                    if (o.name.IndexOf('/') >= 0) throw Fail(specPath, o.name + ": the name must not contain /");
                    if (paths.ContainsKey(o.name)) throw Fail(specPath, "duplicate object name " + o.name);

                    string parentPath = "";
                    if (!string.IsNullOrEmpty(o.parent))
                    {
                        if (!paths.TryGetValue(o.parent, out parentPath))
                        {
                            throw Fail(specPath, o.name + ": parent " + o.parent + " is unknown or comes later");
                        }
                    }
                    paths[o.name] = parentPath.Length == 0 ? o.name : parentPath + "/" + o.name;
                }
            }

            if (spec.instances != null)
            {
                string self = NormalizeAssetPath(spec.prefabPath);
                for (int i = 0; i < spec.instances.Length; i++)
                {
                    SpecInstance n = spec.instances[i];
                    if (n == null || string.IsNullOrEmpty(n.name)) throw Fail(specPath, "instances[" + i + "].name is missing");
                    if (n.name.IndexOf('/') >= 0) throw Fail(specPath, n.name + ": the name must not contain /");
                    if (paths.ContainsKey(n.name)) throw Fail(specPath, "duplicate object name " + n.name);
                    if (string.IsNullOrEmpty(n.prefab) || !n.prefab.EndsWith(".prefab", StringComparison.Ordinal))
                    {
                        throw Fail(specPath, n.name + ": instance prefab must be a path ending with .prefab");
                    }
                    if (NormalizeAssetPath(n.prefab) == self)
                    {
                        throw Fail(specPath, n.name + ": a prefab cannot contain an instance of itself");
                    }

                    string parentPath = "";
                    if (!string.IsNullOrEmpty(n.parent))
                    {
                        if (!paths.TryGetValue(n.parent, out parentPath) || IsInstanceName(spec, n.parent))
                        {
                            throw Fail(specPath, n.name + ": parent " + n.parent + " is unknown or an instance");
                        }
                    }
                    paths[n.name] = parentPath.Length == 0 ? n.name : parentPath + "/" + n.name;
                }
            }
            return paths;
        }

        private static bool IsInstanceName(PrefabSpec spec, string name)
        {
            if (spec.instances == null) return false;
            for (int i = 0; i < spec.instances.Length; i++)
            {
                if (spec.instances[i] != null && spec.instances[i].name == name) return true;
            }
            return false;
        }

        private static string ParentOfPath(string path)
        {
            int k = path.LastIndexOf('/');
            return k < 0 ? "" : path.Substring(0, k);
        }

        private static void ValidateBays(SpecScene sc, string specPath)
        {
            if (sc.bays == null || sc.bays.Length == 0) return;
            HashSet<int> seen = new HashSet<int>();
            for (int i = 0; i < sc.bays.Length; i++)
            {
                SpecBay b = sc.bays[i];
                string where = "scene.bays[" + i + "]";
                if (b == null) throw Fail(specPath, where + " is empty");
                int max = Project.MaxBays;
                if (b.bay < 1 || (max > 0 && b.bay > max))
                {
                    throw Fail(specPath, where + ".bay must be from 1" + (max > 0 ? " to " + max : " up"));
                }
                if (!seen.Add(b.bay)) throw Fail(specPath, where + ": bay " + b.bay + " is listed twice");
                if (string.IsNullOrEmpty(b.anchor) && (b.rectW <= 0f || b.rectH <= 0f))
                {
                    throw Fail(specPath, where + ": give an anchor, or rectW and rectH more than 0");
                }
            }
        }

        // The spec's sample values in spec order. Stops the build on a missing or
        // repeated name, or a value the project does not allow.
        private static SampleValue[] SampleValues(SpecScene sc, string specPath)
        {
            List<SampleValue> result = new List<SampleValue>();
            if (sc.sampleConditions == null) return result.ToArray();

            HashSet<string> seen = new HashSet<string>();
            for (int i = 0; i < sc.sampleConditions.Length; i++)
            {
                SpecPartCondition c = sc.sampleConditions[i];
                string where = "scene.sampleConditions[" + i + "]";
                if (c == null || string.IsNullOrEmpty(c.part)) throw Fail(specPath, where + ".part is missing");
                if (seen.Contains(c.part)) throw Fail(specPath, where + ": part " + c.part + " is listed twice");
                string problem = Project.CheckSampleValue(c.part, c.condition);
                if (problem != null) throw Fail(specPath, where + ": " + problem);
                seen.Add(c.part);
                result.Add(new SampleValue(c.part, c.condition));
            }
            return result.ToArray();
        }

        private static Dictionary<string, Sprite> MakeSprites(PrefabSpec spec, string specPath, ref bool changed)
        {
            Dictionary<string, Sprite> result = new Dictionary<string, Sprite>();
            if (spec.sprites == null) return result;
            for (int i = 0; i < spec.sprites.Length; i++)
            {
                SpecSprite s = spec.sprites[i];
                Sprite sprite = MakeSprite(s, specPath, ref changed);
                result[s.key] = sprite;
                Debug.Log("MADE: " + s.path);
            }
            return result;
        }

        // changed is set to true when the PNG was made or an import setting was fixed.
        private static Sprite MakeSprite(SpecSprite s, string specPath, ref bool changed)
        {
            string folder = Path.GetDirectoryName(s.path);
            if (!string.IsNullOrEmpty(folder)) Directory.CreateDirectory(folder);

            if (!File.Exists(s.path))
            {
                Texture2D tex = new Texture2D(4, 4, TextureFormat.RGBA32, false);
                Color32[] pixels = new Color32[16];
                for (int i = 0; i < pixels.Length; i++) pixels[i] = new Color32(255, 255, 255, 255);
                tex.SetPixels32(pixels);
                tex.Apply();
                File.WriteAllBytes(s.path, tex.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(tex);
                AssetDatabase.ImportAsset(s.path, ImportAssetOptions.ForceSynchronousImport);
                changed = true;
            }

            TextureImporter importer = AssetImporter.GetAtPath(s.path) as TextureImporter;
            if (importer == null) throw Fail(specPath, "sprite file is not a texture: " + s.path);

            // Only touch the importer (and so the .meta file) when a setting differs.
            bool dirty = false;
            if (importer.textureType != TextureImporterType.Sprite)
            {
                importer.textureType = TextureImporterType.Sprite;
                dirty = true;
            }
            if (importer.spriteImportMode != SpriteImportMode.Single)
            {
                importer.spriteImportMode = SpriteImportMode.Single;
                dirty = true;
            }
            if (!Mathf.Approximately(importer.spritePixelsPerUnit, s.pixelsPerUnit))
            {
                importer.spritePixelsPerUnit = s.pixelsPerUnit;
                dirty = true;
            }
            if (importer.filterMode != FilterMode.Point)
            {
                importer.filterMode = FilterMode.Point;
                dirty = true;
            }
            if (importer.mipmapEnabled)
            {
                importer.mipmapEnabled = false;
                dirty = true;
            }
            if (!importer.alphaIsTransparency)
            {
                importer.alphaIsTransparency = true;
                dirty = true;
            }

            TextureImporterSettings settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            if (settings.spriteAlignment != (int)SpriteAlignment.Custom ||
                !Mathf.Approximately(settings.spritePivot.x, s.pivotX) ||
                !Mathf.Approximately(settings.spritePivot.y, s.pivotY))
            {
                settings.spriteAlignment = (int)SpriteAlignment.Custom;
                settings.spritePivot = new Vector2(s.pivotX, s.pivotY);
                importer.SetTextureSettings(settings);
                dirty = true;
            }
            if (dirty)
            {
                importer.SaveAndReimport();
                changed = true;
            }

            Sprite loaded = AssetDatabase.LoadAssetAtPath<Sprite>(s.path);
            if (loaded == null) throw Fail(specPath, "sprite could not be loaded: " + s.path);
            return loaded;
        }

        /// <summary>
        /// Reads a color: "#RRGGBB", "#RRGGBBAA", or the name of a Color field of
        /// the project's color class (IBuilderProject.ColorNames, any letter case). Empty means white. A bad color stops the
        /// build (InvalidOperationException).
        /// </summary>
        public static Color ParseColor(string text, string specPath, string where)
        {
            if (string.IsNullOrEmpty(text)) return Color.white;
            if (text.StartsWith("#", StringComparison.Ordinal))
            {
                Color color;
                if (ColorUtility.TryParseHtmlString(text, out color)) return color;
            }
            else if (Project.ColorNames != null)
            {
                FieldInfo[] fields = Project.ColorNames.GetFields(BindingFlags.Public | BindingFlags.Static);
                for (int i = 0; i < fields.Length; i++)
                {
                    if (fields[i].FieldType == typeof(Color) &&
                        string.Equals(fields[i].Name, text, StringComparison.OrdinalIgnoreCase))
                    {
                        return (Color)fields[i].GetValue(null);
                    }
                }
            }
            throw Fail(specPath, where + ": bad color " + text);
        }

        private static float OneIfZero(float v)
        {
            return v == 0f ? 1f : v;
        }

        private static bool Listed(string[] names, string name)
        {
            if (names == null) return false;
            for (int i = 0; i < names.Length; i++)
            {
                if (names[i] == name) return true;
            }
            return false;
        }

        private static bool Listed(SpecObject o, string name)
        {
            return Listed(o.components, name);
        }

        private static void DestroyIfPresent<T>(GameObject go) where T : Component
        {
            T c = go.GetComponent<T>();
            if (c != null) UnityEngine.Object.DestroyImmediate(c);
        }

        // Sets local position and scale from the spec, only when they differ.
        private static void ApplyTransform(Transform t, SpecObject o)
        {
            Vector3 pos = new Vector3(o.posX, o.posY, o.posZ);
            if (t.localPosition != pos) t.localPosition = pos;
            Vector3 scale = new Vector3(OneIfZero(o.scaleX), OneIfZero(o.scaleY), OneIfZero(o.scaleZ));
            if (t.localScale != scale) t.localScale = scale;
        }

        // Sets position, scale and active state of a prefab instance, only when they differ.
        private static void ApplyInstanceState(GameObject go, SpecInstance n)
        {
            Transform t = go.transform;
            Vector3 pos = new Vector3(n.posX, n.posY, n.posZ);
            if (t.localPosition != pos) t.localPosition = pos;
            Vector3 scale = new Vector3(OneIfZero(n.scaleX), OneIfZero(n.scaleY), OneIfZero(n.scaleZ));
            if (t.localScale != scale) t.localScale = scale;
            bool wantActive = !n.hidden;
            if (go.activeSelf != wantActive) go.SetActive(wantActive);
        }

        // ---- instance changes (overrides inside an instance)

        // Brings the overrides inside an instance in line with the spec: every
        // overridden component value below the instance root is reverted, then the
        // listed changes are set again. The instance root's own transform and active
        // state are not touched.
        private static void ApplyInstanceChanges(GameObject instance, SpecInstance n,
            Dictionary<string, Sprite> sprites, string specPath)
        {
            RevertInnerOverrides(instance);
            if (n.changes == null) return;
            for (int i = 0; i < n.changes.Length; i++)
            {
                ApplyInstanceChange(instance, n, n.changes[i], sprites, specPath);
            }
        }

        // Reverts every overridden value on the components of the instance, except
        // the instance root's own transform.
        private static void RevertInnerOverrides(GameObject instance)
        {
            Component[] comps = instance.GetComponentsInChildren<Component>(true);
            for (int i = 0; i < comps.Length; i++)
            {
                Component c = comps[i];
                if (c == null || c == instance.transform) continue;

                List<string> paths = new List<string>();
                SerializedObject so = new SerializedObject(c);
                SerializedProperty p = so.GetIterator();
                bool enter = true;
                while (p.Next(enter))
                {
                    enter = true;
                    if (p.propertyType == SerializedPropertyType.Generic) continue;
                    if (p.prefabOverride) paths.Add(p.propertyPath);
                }
                for (int k = 0; k < paths.Count; k++)
                {
                    SerializedObject fresh = new SerializedObject(c);
                    SerializedProperty prop = fresh.FindProperty(paths[k]);
                    if (prop != null && prop.prefabOverride)
                    {
                        PrefabUtility.RevertPropertyOverride(prop, InteractionMode.AutomatedAction);
                    }
                }
            }
        }

        // A color or a vector is saved by Unity as one override per part (r, g, b, a
        // or x, y, z), and only for the parts whose value changed. A part left out
        // would follow the inner prefab, so a changed color would mix with the inner
        // color later. This makes every part an override: each part is set to a
        // different value and back to its own value through SerializedObject, so
        // Unity records it. The final value is unchanged. The prefab instance's
        // other modifications are not read or rewritten.
        private static void EnsureLeafOverrides(Component comp, string propPath)
        {
            SerializedObject so = new SerializedObject(comp);
            SerializedProperty prop = so.FindProperty(propPath);
            if (prop == null) return;
            if (prop.propertyType != SerializedPropertyType.Color &&
                prop.propertyType != SerializedPropertyType.Vector3) return;

            List<string> leafPaths = new List<string>();
            SerializedProperty end = prop.GetEndProperty();
            SerializedProperty leaf = prop.Copy();
            bool enter = true;
            while (leaf.Next(enter) && !SerializedProperty.EqualContents(leaf, end))
            {
                enter = true;
                if (leaf.propertyType == SerializedPropertyType.Float) leafPaths.Add(leaf.propertyPath);
            }

            for (int i = 0; i < leafPaths.Count; i++)
            {
                SerializedObject first = new SerializedObject(comp);
                SerializedProperty a = first.FindProperty(leafPaths[i]);
                if (a == null) continue;
                float value = a.floatValue;
                a.floatValue = value + 1f;
                first.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.RecordPrefabInstancePropertyModifications(comp);

                SerializedObject second = new SerializedObject(comp);
                SerializedProperty b = second.FindProperty(leafPaths[i]);
                if (b == null) continue;
                b.floatValue = value;
                second.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.RecordPrefabInstancePropertyModifications(comp);
            }
        }

        private static Vector3 ParseVector3(string text, string specPath, string where)
        {
            string[] parts = (text ?? "").Split(',');
            float x, y, z;
            if (parts.Length != 3 ||
                !float.TryParse(parts[0].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out x) ||
                !float.TryParse(parts[1].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out y) ||
                !float.TryParse(parts[2].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out z))
            {
                throw Fail(specPath, where + ": a position must be \"x,y,z\", got \"" + text + "\"");
            }
            return new Vector3(x, y, z);
        }

        private static void ApplyInstanceChange(GameObject instance, SpecInstance n, SpecInstanceChange c,
            Dictionary<string, Sprite> sprites, string specPath)
        {
            string objPath = c.@object ?? "";
            string where = n.name + " change " + c.kind + " on \"" + objPath + "\"";
            GameObject target = instance;
            if (objPath.Length > 0)
            {
                Transform found = instance.transform.Find(objPath);
                if (found == null) throw Fail(specPath, where + ": no object " + objPath + " inside the inner prefab");
                target = found.gameObject;
            }
            string value = c.value ?? "";

            Component comp;
            SerializedObject so;
            SerializedProperty prop;
            switch (c.kind)
            {
                case "position":
                {
                    Vector3 pos = ParseVector3(value, specPath, where);
                    comp = target.transform;
                    so = new SerializedObject(comp);
                    prop = so.FindProperty("m_LocalPosition");
                    if (prop == null) throw Fail(specPath, where + ": the object has no local position");
                    if (prop.vector3Value != pos) prop.vector3Value = pos;
                    break;
                }
                case "sprite":
                {
                    Sprite sprite;
                    if (!sprites.TryGetValue(value, out sprite))
                    {
                        throw Fail(specPath, where + ": unknown sprite key " + value);
                    }
                    comp = target.GetComponent<SpriteRenderer>();
                    if (comp == null) throw Fail(specPath, where + ": the object has no SpriteRenderer");
                    so = new SerializedObject(comp);
                    prop = so.FindProperty("m_Sprite");
                    if (prop == null) throw Fail(specPath, where + ": no sprite field");
                    if (prop.objectReferenceValue != sprite) prop.objectReferenceValue = sprite;
                    break;
                }
                case "color":
                {
                    Color color = ParseColor(value, specPath, where);
                    comp = target.GetComponent<SpriteRenderer>();
                    string colorField = "m_Color";
                    if (comp == null)
                    {
                        comp = target.GetComponent<TMPro.TMP_Text>();
                        colorField = "m_fontColor";
                    }
                    if (comp == null)
                    {
                        comp = target.GetComponent<TextMesh>();
                        colorField = "m_Color";
                    }
                    if (comp == null) throw Fail(specPath, where + ": the object has no sprite or text to color");
                    so = new SerializedObject(comp);
                    prop = so.FindProperty(colorField);
                    if (prop == null) throw Fail(specPath, where + ": no color field " + colorField);
                    if (prop.colorValue != color) prop.colorValue = color;
                    break;
                }
                case "text":
                {
                    if (!string.IsNullOrEmpty(c.component))
                    {
                        Type type = FindComponentType(c.component);
                        if (type == null) throw Fail(specPath, where + ": unknown component " + c.component);
                        comp = target.GetComponent(type);
                    }
                    else
                    {
                        comp = target.GetComponent<TMPro.TMP_Text>();
                        if (comp == null) comp = target.GetComponent<TextMesh>();
                    }
                    if (comp == null) throw Fail(specPath, where + ": the object has no text component");
                    so = new SerializedObject(comp);
                    prop = so.FindProperty("m_text");
                    if (prop == null) prop = so.FindProperty("m_Text");
                    if (prop == null || prop.propertyType != SerializedPropertyType.String)
                    {
                        throw Fail(specPath, where + ": " + comp.GetType().Name + " has no text field");
                    }
                    if (prop.stringValue != value) prop.stringValue = value;
                    break;
                }
                default:
                {
                    Type type = FindComponentType(c.component);
                    if (type == null) throw Fail(specPath, where + ": unknown component " + c.component);
                    comp = target.GetComponent(type);
                    if (comp == null) throw Fail(specPath, where + ": the object has no " + c.component);
                    so = new SerializedObject(comp);
                    prop = so.FindProperty(c.field);
                    if (prop == null) throw Fail(specPath, where + ": " + c.component + " has no field " + c.field);
                    SetPlainValue(prop, value, specPath, where);
                    break;
                }
            }
            string propPath = prop.propertyPath;
            so.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.RecordPrefabInstancePropertyModifications(comp);
            EnsureLeafOverrides(comp, propPath);
        }

        // Sets a plain value (number, flag, text, enum, color, Vector3) only when it differs.
        private static void SetPlainValue(SerializedProperty prop, string value, string specPath, string where)
        {
            switch (prop.propertyType)
            {
                case SerializedPropertyType.Integer:
                {
                    long l;
                    if (!long.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out l))
                    {
                        throw Fail(specPath, where + ": not a whole number: " + value);
                    }
                    if (prop.longValue != l) prop.longValue = l;
                    return;
                }
                case SerializedPropertyType.Float:
                {
                    float f;
                    if (!float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out f))
                    {
                        throw Fail(specPath, where + ": not a number: " + value);
                    }
                    if (prop.floatValue != f) prop.floatValue = f;
                    return;
                }
                case SerializedPropertyType.Boolean:
                {
                    if (value != "true" && value != "false")
                    {
                        throw Fail(specPath, where + ": a flag must be true or false: " + value);
                    }
                    bool b = value == "true";
                    if (prop.boolValue != b) prop.boolValue = b;
                    return;
                }
                case SerializedPropertyType.String:
                    if (prop.stringValue != value) prop.stringValue = value;
                    return;
                case SerializedPropertyType.Enum:
                {
                    int index = Array.IndexOf(prop.enumNames, value);
                    if (index < 0) throw Fail(specPath, where + ": unknown enum name " + value);
                    if (prop.enumValueIndex != index) prop.enumValueIndex = index;
                    return;
                }
                case SerializedPropertyType.Color:
                {
                    Color color = ParseColor(value, specPath, where);
                    if (prop.colorValue != color) prop.colorValue = color;
                    return;
                }
                case SerializedPropertyType.Vector3:
                {
                    Vector3 v = ParseVector3(value, specPath, where);
                    if (prop.vector3Value != v) prop.vector3Value = v;
                    return;
                }
                default:
                    throw Fail(specPath, where + ": a field of type " + prop.propertyType + " is not supported");
            }
        }

        // Places a real prefab instance (not a copy) of the inner prefab under the parent.
        private static GameObject MakeInstance(SpecInstance n, Transform parent, Dictionary<string, Sprite> sprites,
            string specPath)
        {
            string innerPath = NormalizeAssetPath(n.prefab);
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(innerPath);
            if (prefab == null)
            {
                throw Fail(specPath, n.name + ": instance prefab was not found: " + innerPath +
                    " (the spec that makes it must be built first)");
            }
            GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            if (go == null) throw Fail(specPath, n.name + ": the prefab could not be placed: " + innerPath);
            go.name = n.name;
            ApplyInstanceState(go, n);
            ApplyInstanceChanges(go, n, sprites, specPath);
            return go;
        }

        // Makes a new object from the spec.
        private static GameObject MakeObject(SpecObject o, Transform parent, Dictionary<string, Sprite> sprites,
            string specPath)
        {
            GameObject go = new GameObject(o.name);
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(o.posX, o.posY, o.posZ);
            go.transform.localScale = new Vector3(OneIfZero(o.scaleX), OneIfZero(o.scaleY), OneIfZero(o.scaleZ));
            ApplyContent(go, o, sprites, specPath);
            // A TextMeshPro text swaps the Transform for a RectTransform: set it again.
            ApplyTransform(go.transform, o);
            return go;
        }

        // Brings the sprite, text and components of an object in line with the spec.
        // Works on a new object and on an existing one: it only sets what differs.
        private static void ApplyContent(GameObject go, SpecObject o, Dictionary<string, Sprite> sprites,
            string specPath)
        {
            ApplySprite(go, o, sprites, specPath);
            ApplyText(go, o, specPath);
            ApplyComponentList(go, o, specPath);

            if (string.IsNullOrEmpty(o.sprite) && !Listed(o, "SpriteRenderer")) DestroyIfPresent<SpriteRenderer>(go);

            // Hidden flag: an object with "hidden": true is saved inactive.
            bool wantActive = !o.hidden;
            if (go.activeSelf != wantActive) go.SetActive(wantActive);
        }

        /// <summary>
        /// Adds the components the spec lists (by type name) and removes the
        /// project's own components the spec does not list.
        /// </summary>
        public static void ApplyComponentList(GameObject go, SpecObject o, string specPath)
        {
            if (o.components != null)
            {
                for (int i = 0; i < o.components.Length; i++)
                {
                    AddComponentByName(go, o.components[i], o.sortingOrder, specPath);
                }
            }
            RemoveUnlistedProjectComponents(go, o.components);
        }

        /// <summary>
        /// Removes every component of the project's own types (see IsProjectType)
        /// that is not in the list of type names. A TextKeyView is left to the text
        /// rules. Components of other types are not touched.
        /// </summary>
        public static void RemoveUnlistedProjectComponents(GameObject go, string[] listed)
        {
            MonoBehaviour[] comps = go.GetComponents<MonoBehaviour>();
            for (int i = 0; i < comps.Length; i++)
            {
                MonoBehaviour c = comps[i];
                if (c == null) continue;
                Type t = c.GetType();
                if (!IsProjectType(t) || t == typeof(TextKeyView)) continue;
                if (Listed(listed, t.Name)) continue;
                UnityEngine.Object.DestroyImmediate(c);
            }
        }

        private static void ApplySprite(GameObject go, SpecObject o, Dictionary<string, Sprite> sprites,
            string specPath)
        {
            if (string.IsNullOrEmpty(o.sprite)) return;

            Sprite sprite;
            if (!sprites.TryGetValue(o.sprite, out sprite))
            {
                throw Fail(specPath, o.name + ": unknown sprite key " + o.sprite);
            }
            SpriteRenderer sr = go.GetComponent<SpriteRenderer>();
            if (sr == null) sr = go.AddComponent<SpriteRenderer>();
            if (sr.sprite != sprite) sr.sprite = sprite;
            Color color = ParseColor(o.color, specPath, o.name);
            if (sr.color != color) sr.color = color;
            if (sr.sortingOrder != o.sortingOrder) sr.sortingOrder = o.sortingOrder;
        }

        /// <summary>
        /// Builds the text part of one object the way the builder does (a TextMesh
        /// text element, a TextMeshPro text, or no text). Public for tests.
        /// </summary>
        public static void BuildTextElement(GameObject go, SpecObject o, string specPath)
        {
            ApplyText(go, o, specPath);
        }

        // A TextMeshPro text (MeshRenderer component): the project's default TMP
        // font, a box of textWidth x textHeight, word wrap on. It has no
        // TextKeyView: a view script writes its text. Sets only what differs.
        private static void ApplyTmpText(GameObject go, SpecObject o, string specPath)
        {
            if (!string.IsNullOrEmpty(o.textKey))
            {
                throw Fail(specPath, o.name + ": a textMeshPro text takes no textKey (a view writes its text)");
            }
            if (o.textWidth <= 0f || o.textHeight <= 0f)
            {
                throw Fail(specPath, o.name + ": textWidth and textHeight must be more than 0 with textMeshPro");
            }
            if (o.textSize < 0f) throw Fail(specPath, o.name + ": textSize must not be negative");

            TMPro.TMP_FontAsset font = TMPro.TMP_Settings.defaultFontAsset;
            if (font == null)
            {
                throw Fail(specPath, o.name + ": the TMP default font could not be loaded (TMP Essential Resources)");
            }

            TMPro.TextAlignmentOptions alignment;
            switch (string.IsNullOrEmpty(o.textAlign) ? "center" : o.textAlign)
            {
                case "left":
                    alignment = TMPro.TextAlignmentOptions.MidlineLeft;
                    break;
                case "center":
                    alignment = TMPro.TextAlignmentOptions.Midline;
                    break;
                case "right":
                    alignment = TMPro.TextAlignmentOptions.MidlineRight;
                    break;
                default:
                    throw Fail(specPath, o.name + ": textAlign must be left, center or right");
            }
            Color color = ParseColor(o.textColor, specPath, o.name);

            // Leave no TextMesh text parts on this object.
            DestroyIfPresent<TextKeyView>(go);
            DestroyIfPresent<TextMesh>(go);

            TMPro.TextMeshPro tmp = go.GetComponent<TMPro.TextMeshPro>();
            if (tmp == null) tmp = go.AddComponent<TMPro.TextMeshPro>();

            if (tmp.font != font) tmp.font = font;
            float fontSize = (o.textSize > 0f ? o.textSize : DefaultTextSize) * TmpFontSizePerUnit;
            if (!Mathf.Approximately(tmp.fontSize, fontSize)) tmp.fontSize = fontSize;
            if (tmp.alignment != alignment) tmp.alignment = alignment;
            if (tmp.textWrappingMode != TMPro.TextWrappingModes.Normal)
            {
                tmp.textWrappingMode = TMPro.TextWrappingModes.Normal;
            }
            if (tmp.color != color) tmp.color = color;

            RectTransform rect = tmp.rectTransform;
            Vector2 size = new Vector2(o.textWidth, o.textHeight);
            if (rect.sizeDelta != size) rect.sizeDelta = size;
            Vector2 middle = new Vector2(0.5f, 0.5f);
            if (rect.pivot != middle) rect.pivot = middle;

            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            if (mr != null && mr.sortingOrder != o.sortingOrder) mr.sortingOrder = o.sortingOrder;
        }

        // A text element: a TextMesh with a built-in font, and a TextKeyView that
        // fills it from the text key. Sets only what differs. With no textKey, the
        // text parts are removed. With textMeshPro, a TextMeshPro text is built.
        private static void ApplyText(GameObject go, SpecObject o, string specPath)
        {
            if (o.textMeshPro)
            {
                ApplyTmpText(go, o, specPath);
                return;
            }

            // Not a TextMeshPro text: remove one that was there (before its renderer).
            DestroyIfPresent<TMPro.TextMeshPro>(go);

            if (string.IsNullOrEmpty(o.textKey))
            {
                if (!Listed(o, "TextKeyView")) DestroyIfPresent<TextKeyView>(go);
                TextMesh old = go.GetComponent<TextMesh>();
                if (old != null)
                {
                    UnityEngine.Object.DestroyImmediate(old);
                    DestroyIfPresent<MeshRenderer>(go);
                }
                return;
            }

            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (font == null) throw Fail(specPath, o.name + ": the built-in font could not be loaded");

            TextAnchor anchor;
            TextAlignment alignment;
            switch (string.IsNullOrEmpty(o.textAlign) ? "center" : o.textAlign)
            {
                case "left":
                    anchor = TextAnchor.MiddleLeft;
                    alignment = TextAlignment.Left;
                    break;
                case "center":
                    anchor = TextAnchor.MiddleCenter;
                    alignment = TextAlignment.Center;
                    break;
                case "right":
                    anchor = TextAnchor.MiddleRight;
                    alignment = TextAlignment.Right;
                    break;
                default:
                    throw Fail(specPath, o.name + ": textAlign must be left, center or right");
            }
            if (o.textSize < 0f) throw Fail(specPath, o.name + ": textSize must not be negative");

            TextMesh tm = go.GetComponent<TextMesh>();
            if (tm == null) tm = go.AddComponent<TextMesh>();
            if (tm.font != font) tm.font = font;
            if (tm.fontSize != TextFontSize) tm.fontSize = TextFontSize;
            float characterSize = (o.textSize > 0f ? o.textSize : DefaultTextSize) / TextSizeDivisor;
            if (!Mathf.Approximately(tm.characterSize, characterSize)) tm.characterSize = characterSize;
            if (tm.anchor != anchor) tm.anchor = anchor;
            if (tm.alignment != alignment) tm.alignment = alignment;
            Color color = ParseColor(o.textColor, specPath, o.name);
            if (tm.color != color) tm.color = color;

            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                if (mr.sharedMaterial != font.material) mr.sharedMaterial = font.material;
                if (mr.sortingOrder != o.sortingOrder) mr.sortingOrder = o.sortingOrder;
            }

            bool refresh = false;
            TextKeyView view = go.GetComponent<TextKeyView>();
            if (view == null)
            {
                view = go.AddComponent<TextKeyView>();
                refresh = true;
            }
            if (view.textKey != o.textKey)
            {
                view.textKey = o.textKey;
                refresh = true;
            }
            if (view.textMesh != tm)
            {
                view.textMesh = tm;
                refresh = true;
            }
            if (refresh) view.Refresh();
        }

        /// <summary>
        /// Attaches a component by type name (see the COMPONENT RULES in the header
        /// comment). Does nothing when the component is already there. An unknown
        /// name stops the build.
        /// </summary>
        public static void AddComponentByName(GameObject go, string name, int sortingOrder, string specPath)
        {
            switch (name)
            {
                case "SpriteRenderer":
                    if (go.GetComponent<SpriteRenderer>() == null) go.AddComponent<SpriteRenderer>();
                    return;
                case "TextKeyView":
                    if (go.GetComponent<TextKeyView>() == null) go.AddComponent<TextKeyView>();
                    return;
                case "Canvas":
                    Canvas canvas = go.GetComponent<Canvas>();
                    if (canvas == null) UiParts.MakeCanvas(go, sortingOrder);
                    else if (canvas.sortingOrder != sortingOrder) canvas.sortingOrder = sortingOrder;
                    return;
                case "Image":
                    if (go.GetComponent<CanvasRenderer>() == null) UiParts.MakeImage(go);
                    return;
                case "Button":
                    if (UiParts.GetButton(go) == null) UiParts.MakeButton(go);
                    return;
            }

            Type type = FindComponentType(name);
            if (type == null || type.IsAbstract) throw Fail(specPath, go.name + ": unknown component " + name);
            if (go.GetComponent(type) == null) go.AddComponent(type);
        }

        private static Component GetComponentByName(GameObject go, string name, string specPath)
        {
            Component c;
            if (name == "Transform")
            {
                c = go.transform;
            }
            else
            {
                Type type = FindComponentType(name);
                if (type == null) throw Fail(specPath, "unknown component " + name);
                c = go.GetComponent(type);
            }
            if (c == null) throw Fail(specPath, go.name + " has no " + name);
            return c;
        }

        private static UnityEngine.Object GetTargetByType(GameObject go, string type, string specPath)
        {
            switch (type)
            {
                case "GameObject":
                    return go;
                case "Transform":
                    return go.transform;
                case "SpriteRenderer":
                    SpriteRenderer sr = go.GetComponent<SpriteRenderer>();
                    if (sr == null) throw Fail(specPath, go.name + " has no SpriteRenderer");
                    return sr;
                case "TextKeyView":
                    TextKeyView tv = go.GetComponent<TextKeyView>();
                    if (tv == null) throw Fail(specPath, go.name + " has no TextKeyView (give it a textKey)");
                    return tv;
                case "Button":
                    Component button = UiParts.GetButton(go);
                    if (button == null) throw Fail(specPath, go.name + " has no Button (add the \"Button\" component)");
                    return button;
            }
            Type found = FindComponentType(type);
            if (found == null) throw Fail(specPath, "unknown targetType " + type);
            Component c = go.GetComponent(found);
            if (c == null) throw Fail(specPath, go.name + " has no " + type);
            return c;
        }

        /// <summary>
        /// Loads the prefab file a link points at (targetPrefab) and gives what the
        /// link should hold: the prefab's GameObject (targetType empty or
        /// "GameObject") or a component on the prefab's root (see GetTargetByType).
        /// A path that is not a .prefab file, or a prefab that cannot be loaded,
        /// stops the build.
        /// </summary>
        public static UnityEngine.Object ResolvePrefabTarget(string prefabPath, string targetType, string specPath)
        {
            if (string.IsNullOrEmpty(prefabPath) || !prefabPath.EndsWith(".prefab", StringComparison.Ordinal))
            {
                throw Fail(specPath, "link targetPrefab must be a path ending with .prefab: " + prefabPath);
            }
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (prefab == null) throw Fail(specPath, "link targetPrefab was not found: " + prefabPath);
            if (string.IsNullOrEmpty(targetType)) return prefab;
            return GetTargetByType(prefab, targetType, specPath);
        }

        // Builds a whole prefab content from scratch (the prefab does not exist yet).
        private static GameObject MakePrefabContent(PrefabSpec spec, Dictionary<string, Sprite> sprites,
            string specPath)
        {
            Dictionary<string, GameObject> map = new Dictionary<string, GameObject>();
            GameObject root = MakeObject(spec.root, null, sprites, specPath);
            try
            {
                map[spec.root.name] = root;

                if (spec.objects != null)
                {
                    for (int i = 0; i < spec.objects.Length; i++)
                    {
                        SpecObject o = spec.objects[i];
                        if (string.IsNullOrEmpty(o.name)) throw Fail(specPath, "objects[" + i + "].name is missing");
                        if (map.ContainsKey(o.name)) throw Fail(specPath, "duplicate object name " + o.name);

                        Transform parent = root.transform;
                        if (!string.IsNullOrEmpty(o.parent))
                        {
                            GameObject p;
                            if (!map.TryGetValue(o.parent, out p))
                            {
                                throw Fail(specPath, o.name + ": parent " + o.parent + " is unknown or comes later");
                            }
                            parent = p.transform;
                        }
                        map[o.name] = MakeObject(o, parent, sprites, specPath);
                    }
                }

                if (spec.instances != null)
                {
                    for (int i = 0; i < spec.instances.Length; i++)
                    {
                        SpecInstance n = spec.instances[i];
                        Transform parent = root.transform;
                        if (!string.IsNullOrEmpty(n.parent))
                        {
                            GameObject p;
                            if (!map.TryGetValue(n.parent, out p))
                            {
                                throw Fail(specPath, n.name + ": parent " + n.parent + " is unknown");
                            }
                            parent = p.transform;
                        }
                        map[n.name] = MakeInstance(n, parent, sprites, specPath);
                    }
                }

                if (spec.links != null)
                {
                    for (int i = 0; i < spec.links.Length; i++)
                    {
                        ApplyLink(spec.links[i], map, specPath);
                    }
                }
                return root;
            }
            catch (Exception)
            {
                UnityEngine.Object.DestroyImmediate(root);
                throw;
            }
        }

        // The shape of a variant spec: a base that is not the prefab itself, no
        // objects, instances or links, and changes in the same shape as instance changes.
        private static void ValidateVariant(PrefabSpec spec, string specPath)
        {
            bool hasChanges = spec.changes != null && spec.changes.Length > 0;
            if (string.IsNullOrEmpty(spec.basePrefab))
            {
                if (hasChanges) throw Fail(specPath, "changes needs basePrefab (only a variant has its own changes)");
                return;
            }
            string basePath = NormalizeAssetPath(spec.basePrefab);
            if (!basePath.EndsWith(".prefab", StringComparison.Ordinal))
            {
                throw Fail(specPath, "basePrefab must end with .prefab: " + basePath);
            }
            if (basePath == NormalizeAssetPath(spec.prefabPath))
            {
                throw Fail(specPath, "basePrefab is the prefab itself: " + basePath);
            }
            if ((spec.objects != null && spec.objects.Length > 0) ||
                (spec.instances != null && spec.instances.Length > 0) ||
                (spec.links != null && spec.links.Length > 0))
            {
                throw Fail(specPath, "a variant spec (basePrefab) cannot have objects, instances or links, only changes");
            }
            SpecInstance holder = new SpecInstance();
            holder.name = spec.root.name;
            holder.changes = spec.changes;
            PrefabSpec shape = new PrefabSpec();
            shape.root = spec.root;
            shape.instances = new[] { holder };
            ValidateChanges(shape, specPath);
        }

        // Makes the prefab as a variant of its base. The spec's changes are set with the
        // same override method as for instance changes: each value is pinned as an
        // override, so it stays when the base changes. Without a prefab at the path, a
        // fresh instance of the base gets the changes and is saved as a variant. With
        // one, the saved variant is opened with LoadPrefabContents and patched. Its
        // Signature plus overrides text is compared before and after the patch, and it
        // is saved only when that differs. (A fresh instance's overrides read differently
        // from a saved variant's, so they cannot be compared with each other.) Saving
        // over the path keeps the asset's GUID, so links to it stay.
        // Returns true when the file was written.
        private static bool BuildVariant(PrefabSpec spec, Dictionary<string, Sprite> sprites, string specPath)
        {
            string basePath = NormalizeAssetPath(spec.basePrefab);
            GameObject basePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(basePath);
            if (basePrefab == null)
            {
                throw Fail(specPath, "the base prefab was not found: " + basePath +
                    " (the spec that makes it must be built first)");
            }

            GameObject existing = File.Exists(spec.prefabPath)
                ? AssetDatabase.LoadAssetAtPath<GameObject>(spec.prefabPath) : null;
            if (existing != null)
            {
                GameObject source = PrefabUtility.GetCorrespondingObjectFromSource(existing);
                if (PrefabUtility.GetPrefabAssetType(existing) != PrefabAssetType.Variant || source == null ||
                    AssetDatabase.GetAssetPath(source) != basePath)
                {
                    throw Fail(specPath, spec.prefabPath + " exists and is not a variant of " + basePath +
                        ". It was not changed.");
                }
            }

            SpecInstance holder = new SpecInstance();
            holder.name = spec.root.name;
            holder.changes = spec.changes;

            if (existing != null)
            {
                // Patch the saved variant in place and compare before and after, both
                // read the same way. Comparing it with a fresh instance's overrides
                // looked different after a save, so an unchanged spec rewrote the file.
                GameObject content = PrefabUtility.LoadPrefabContents(spec.prefabPath);
                try
                {
                    string before = Signature(content) + "\n#\n" +
                        OverridesText(PrefabUtility.GetPropertyModifications(content));
                    if (content.name != spec.root.name) content.name = spec.root.name;
                    ApplyInstanceChanges(content, holder, sprites, specPath);
                    string after = Signature(content) + "\n#\n" +
                        OverridesText(PrefabUtility.GetPropertyModifications(content));
                    if (before == after)
                    {
                        Debug.Log("UNCHANGED: " + spec.prefabPath);
                        return false;
                    }
                    PrefabUtility.SaveAsPrefabAsset(content, spec.prefabPath);
                    return true;
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(content);
                }
            }

            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(basePrefab);
            if (instance == null) throw Fail(specPath, "the base prefab could not be placed: " + basePath);
            try
            {
                instance.name = spec.root.name;
                ApplyInstanceChanges(instance, holder, sprites, specPath);
                PrefabUtility.SaveAsPrefabAsset(instance, spec.prefabPath);
                return true;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(instance);
            }
        }

        // The overrides of a prefab instance as sorted text lines, each with the
        // object's name path inside the base, the property, the value and the asset
        // it points at. Equal text means the same overrides.
        private static string OverridesText(PropertyModification[] mods)
        {
            List<string> lines = new List<string>();
            if (mods != null)
            {
                for (int i = 0; i < mods.Length; i++)
                {
                    PropertyModification m = mods[i];
                    if (m == null || m.target == null) continue;
                    string owner = m.target.name;
                    Component c = m.target as Component;
                    GameObject g = m.target as GameObject;
                    if (c != null) owner = PathIn(c.transform, c.transform.root) + "|" + c.GetType().Name;
                    else if (g != null) owner = PathIn(g.transform, g.transform.root) + "|GameObject";
                    string reference = m.objectReference == null ? "" :
                        AssetDatabase.GetAssetPath(m.objectReference) + ":" + m.objectReference.name;
                    lines.Add(owner + "|" + m.propertyPath + "=" + m.value + "|" + reference);
                }
            }
            lines.Sort(StringComparer.Ordinal);
            return string.Join("\n", lines.ToArray());
        }

        // Opens the existing prefab, patches it to match the spec and saves it back
        // to the same asset, but only when the patch really changed something. On an
        // error nothing is saved. Returns true when the prefab was changed and saved.
        private static bool PatchPrefab(PrefabSpec spec, Dictionary<string, Sprite> sprites, string specPath)
        {
            GameObject root = PrefabUtility.LoadPrefabContents(spec.prefabPath);
            try
            {
                string before = Signature(root);
                PatchContent(spec, root, sprites, specPath);
                string after = Signature(root);
                if (before == after)
                {
                    Debug.Log("UNCHANGED: " + spec.prefabPath);
                    return false;
                }
                PrefabUtility.SaveAsPrefabAsset(root, spec.prefabPath);
                return true;
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        // ---- content signature: a text that changes when anything saved in the
        // prefab changes (objects, order, active flag, components, every property).

        private static string Signature(GameObject root)
        {
            StringBuilder sb = new StringBuilder();
            SignatureWalk(root.transform, root.transform, sb);
            return sb.ToString();
        }

        private static string PathIn(Transform t, Transform root)
        {
            if (t == root) return "<root>";
            string path = t.name;
            Transform p = t.parent;
            while (p != null && p != root)
            {
                path = p.name + "/" + path;
                p = p.parent;
            }
            return path;
        }

        private static void SignatureWalk(Transform t, Transform root, StringBuilder sb)
        {
            GameObject go = t.gameObject;
            sb.Append('[').Append(PathIn(t, root)).Append('|').Append(go.activeSelf ? '1' : '0').Append('\n');
            Component[] comps = go.GetComponents<Component>();
            for (int i = 0; i < comps.Length; i++)
            {
                Component c = comps[i];
                if (c == null) continue;
                sb.Append('<').Append(c.GetType().FullName).Append('\n');
                SerializedObject so = new SerializedObject(c);
                SerializedProperty p = so.GetIterator();
                bool enter = true;
                while (p.Next(enter))
                {
                    enter = true;
                    if (p.propertyType == SerializedPropertyType.Generic) continue;
                    sb.Append(p.propertyPath).Append('=').Append(ValueText(p, root)).Append('\n');
                }
            }
            for (int i = 0; i < t.childCount; i++) SignatureWalk(t.GetChild(i), root, sb);
        }

        private static string Num(float v)
        {
            return v.ToString("R", CultureInfo.InvariantCulture);
        }

        private static string ValueText(SerializedProperty p, Transform root)
        {
            switch (p.propertyType)
            {
                case SerializedPropertyType.Integer:
                case SerializedPropertyType.LayerMask:
                case SerializedPropertyType.ArraySize:
                case SerializedPropertyType.Enum:
                case SerializedPropertyType.Character:
                    return p.longValue.ToString(CultureInfo.InvariantCulture);
                case SerializedPropertyType.Boolean:
                    return p.boolValue ? "true" : "false";
                case SerializedPropertyType.Float:
                    return Num(p.floatValue);
                case SerializedPropertyType.String:
                    return p.stringValue;
                case SerializedPropertyType.Color:
                    Color col = p.colorValue;
                    return Num(col.r) + "," + Num(col.g) + "," + Num(col.b) + "," + Num(col.a);
                case SerializedPropertyType.Vector2:
                    Vector2 v2 = p.vector2Value;
                    return Num(v2.x) + "," + Num(v2.y);
                case SerializedPropertyType.Vector3:
                    Vector3 v3 = p.vector3Value;
                    return Num(v3.x) + "," + Num(v3.y) + "," + Num(v3.z);
                case SerializedPropertyType.Vector4:
                    Vector4 v4 = p.vector4Value;
                    return Num(v4.x) + "," + Num(v4.y) + "," + Num(v4.z) + "," + Num(v4.w);
                case SerializedPropertyType.Quaternion:
                    Quaternion q = p.quaternionValue;
                    return Num(q.x) + "," + Num(q.y) + "," + Num(q.z) + "," + Num(q.w);
                case SerializedPropertyType.Rect:
                    Rect r = p.rectValue;
                    return Num(r.x) + "," + Num(r.y) + "," + Num(r.width) + "," + Num(r.height);
                case SerializedPropertyType.Bounds:
                    Bounds bd = p.boundsValue;
                    return Num(bd.center.x) + "," + Num(bd.center.y) + "," + Num(bd.center.z) + "," +
                        Num(bd.size.x) + "," + Num(bd.size.y) + "," + Num(bd.size.z);
                case SerializedPropertyType.ObjectReference:
                    return RefText(p.objectReferenceValue, root);
                default:
                    return p.propertyType.ToString();
            }
        }

        private static string RefText(UnityEngine.Object o, Transform root)
        {
            if (o == null) return "null";
            GameObject go = o as GameObject;
            Component comp = o as Component;
            if (comp != null) go = comp.gameObject;
            if (go != null && go.transform.root == root)
            {
                return "in:" + PathIn(go.transform, root) + ":" + o.GetType().Name;
            }
            return "asset:" + AssetDatabase.GetAssetPath(o) + ":" + o.name;
        }

        // Collects the children the spec does not list. A listed instance (right
        // prefab) is kept whole: its inner children belong to the inner prefab and
        // are not walked. A child at an instance's path that is not an instance of
        // the wanted prefab is stale.
        private static void CollectStale(Transform parent, string parentPath, HashSet<string> wanted,
            Dictionary<string, string> wantedInstances, HashSet<string> seen, List<GameObject> stale)
        {
            for (int i = 0; i < parent.childCount; i++)
            {
                Transform c = parent.GetChild(i);
                string path = parentPath.Length == 0 ? c.name : parentPath + "/" + c.name;

                string innerPrefab;
                if (wantedInstances.TryGetValue(path, out innerPrefab))
                {
                    GameObject g = c.gameObject;
                    bool good = PrefabUtility.IsAnyPrefabInstanceRoot(g) &&
                        PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(g) == innerPrefab &&
                        seen.Add(path);
                    if (!good) stale.Add(g);
                    continue;
                }

                if (wanted.Contains(path) && seen.Add(path))
                {
                    CollectStale(c, path, wanted, wantedInstances, seen, stale);
                }
                else
                {
                    stale.Add(c.gameObject);
                }
            }
        }

        private static void PatchContent(PrefabSpec spec, GameObject root, Dictionary<string, Sprite> sprites,
            string specPath)
        {
            Dictionary<string, string> paths = ObjectPaths(spec, specPath);

            Dictionary<string, string> wantedInstances = new Dictionary<string, string>();
            if (spec.instances != null)
            {
                for (int i = 0; i < spec.instances.Length; i++)
                {
                    SpecInstance n = spec.instances[i];
                    wantedInstances[paths[n.name]] = NormalizeAssetPath(n.prefab);
                }
            }

            // Remove objects the spec does not list (matched by name path).
            HashSet<string> wanted = new HashSet<string>();
            foreach (KeyValuePair<string, string> pair in paths)
            {
                if (pair.Value.Length > 0 && !wantedInstances.ContainsKey(pair.Value)) wanted.Add(pair.Value);
            }
            List<GameObject> stale = new List<GameObject>();
            CollectStale(root.transform, "", wanted, wantedInstances, new HashSet<string>(), stale);
            for (int i = 0; i < stale.Count; i++)
            {
                if (stale[i] != null) UnityEngine.Object.DestroyImmediate(stale[i]);
            }

            if (root.name != spec.root.name) root.name = spec.root.name;
            Dictionary<string, GameObject> map = new Dictionary<string, GameObject>();
            map[spec.root.name] = root;
            ApplyContent(root, spec.root, sprites, specPath);
            ApplyTransform(root.transform, spec.root);

            Dictionary<string, int> nextIndex = new Dictionary<string, int>();
            if (spec.objects != null)
            {
                for (int i = 0; i < spec.objects.Length; i++)
                {
                    SpecObject o = spec.objects[i];
                    string path = paths[o.name];
                    string parentPath = ParentOfPath(path);
                    Transform parent = parentPath.Length == 0 ? root.transform : root.transform.Find(parentPath);
                    if (parent == null) throw Fail(specPath, o.name + ": parent object could not be found");

                    Transform existing = root.transform.Find(path);
                    GameObject go;
                    if (existing == null)
                    {
                        go = MakeObject(o, parent, sprites, specPath);
                    }
                    else
                    {
                        go = existing.gameObject;
                        ApplyContent(go, o, sprites, specPath);
                        ApplyTransform(go.transform, o);
                    }
                    map[o.name] = go;

                    // Child order follows the spec order.
                    int index;
                    nextIndex.TryGetValue(parentPath, out index);
                    if (go.transform.GetSiblingIndex() != index) go.transform.SetSiblingIndex(index);
                    nextIndex[parentPath] = index + 1;
                }
            }

            if (spec.instances != null)
            {
                for (int i = 0; i < spec.instances.Length; i++)
                {
                    SpecInstance n = spec.instances[i];
                    string path = paths[n.name];
                    string parentPath = ParentOfPath(path);
                    Transform parent = parentPath.Length == 0 ? root.transform : root.transform.Find(parentPath);
                    if (parent == null) throw Fail(specPath, n.name + ": parent object could not be found");

                    Transform existing = root.transform.Find(path);
                    GameObject go;
                    if (existing == null)
                    {
                        go = MakeInstance(n, parent, sprites, specPath);
                    }
                    else
                    {
                        go = existing.gameObject;
                        ApplyInstanceState(go, n);
                        ApplyInstanceChanges(go, n, sprites, specPath);
                    }
                    map[n.name] = go;

                    int index;
                    nextIndex.TryGetValue(parentPath, out index);
                    if (go.transform.GetSiblingIndex() != index) go.transform.SetSiblingIndex(index);
                    nextIndex[parentPath] = index + 1;
                }
            }

            if (spec.links != null)
            {
                for (int i = 0; i < spec.links.Length; i++)
                {
                    ApplyLink(spec.links[i], map, specPath);
                }
            }
        }

        // Finds an object by a name from a link: a name in the map, or
        // "<name in the map>/<name path inside it>" (an object inside an instance,
        // or a child of an ordinary object of the spec).
        private static GameObject FindInMap(Dictionary<string, GameObject> map, string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            GameObject go;
            if (map.TryGetValue(name, out go)) return go;
            int k = name.IndexOf('/');
            if (k <= 0 || k >= name.Length - 1) return null;
            if (!map.TryGetValue(name.Substring(0, k), out go)) return null;
            Transform inner = go.transform.Find(name.Substring(k + 1));
            return inner == null ? null : inner.gameObject;
        }

        /// <summary>
        /// Sets one link of a spec. The owner is looked up in the map of objects of
        /// the spec (or inside one of its instances, as "Instance/Path"). The value
        /// is an object of the spec (target, same rule) or a prefab file
        /// (targetPrefab). The field is set only when it differs. Public for tests.
        /// </summary>
        public static void ApplyLink(SpecLink link, Dictionary<string, GameObject> map, string specPath)
        {
            GameObject owner = FindInMap(map, link.owner);
            if (owner == null)
            {
                throw Fail(specPath, "link owner not found: " + link.owner);
            }

            UnityEngine.Object value;
            if (!string.IsNullOrEmpty(link.targetPrefab))
            {
                value = ResolvePrefabTarget(link.targetPrefab, link.targetType, specPath);
            }
            else
            {
                GameObject target = FindInMap(map, link.target);
                if (target == null)
                {
                    throw Fail(specPath, "link target not found: " + link.target);
                }
                value = GetTargetByType(target, link.targetType, specPath);
            }
            if (string.IsNullOrEmpty(link.field)) throw Fail(specPath, "a link has no field");

            Component component = GetComponentByName(owner, link.component, specPath);

            SerializedObject so = new SerializedObject(component);
            SerializedProperty prop = so.FindProperty(link.field);
            if (prop == null) throw Fail(specPath, link.component + " has no field " + link.field);

            if (link.index >= 0)
            {
                if (!prop.isArray) throw Fail(specPath, link.field + " is not an array");
                if (prop.arraySize < link.index + 1) prop.arraySize = link.index + 1;
                SerializedProperty element = prop.GetArrayElementAtIndex(link.index);
                if (!string.IsNullOrEmpty(link.subField))
                {
                    element = element.FindPropertyRelative(link.subField);
                    if (element == null)
                    {
                        throw Fail(specPath, link.field + " elements have no field " + link.subField);
                    }
                }
                if (element.objectReferenceValue != value) element.objectReferenceValue = value;
            }
            else
            {
                if (!string.IsNullOrEmpty(link.subField))
                {
                    throw Fail(specPath, "subField needs an array element (index 0 or more) on " + link.field);
                }
                if (prop.objectReferenceValue != value) prop.objectReferenceValue = value;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static bool SameExact(Vector3 a, Vector3 b)
        {
            return a.x == b.x && a.y == b.y && a.z == b.z;
        }

        // Puts one instance of the prefab in the open scene, or updates the existing
        // one. With an anchor, the anchor decides position and scale. With screen set,
        // the rectangle (reference pixels) decides the position and scale, and the
        // content is centered through ISampleView.CenterOn. An existing instance is
        // kept: only position and scale are set, and only when they differ.
        private static GameObject PlaceOne(GameObject prefab, GameObject existing, string name, Camera cam,
            SpecScene sc, float rx, float ry, float rw, float rh, bool screen, Transform anchor, out bool changed)
        {
            GameObject instance = existing;
            if (instance == null)
            {
                instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                instance.name = name;
            }

            if (anchor != null)
            {
                bool moved = PlaceAtAnchor(instance, anchor);
                changed = existing == null || moved;
                return instance;
            }

            Vector3 pos;
            float scale;
            if (screen)
            {
                float depth = Mathf.Abs(cam.transform.position.z);
                float vx = (rx + rw / 2f) / sc.refWidth;
                float vy = 1f - (ry + rh / 2f) / sc.refHeight;
                pos = cam.ViewportToWorldPoint(new Vector3(vx, vy, depth));
                pos.z = 0f;
                float unitsPerPixel = 2f * cam.orthographicSize / sc.refHeight;
                scale = rh * unitsPerPixel / sc.contentHeight;
                pos += new Vector3(0f, sc.offsetY * scale, 0f);
            }
            else
            {
                pos = new Vector3(sc.worldX, sc.worldY, 0f);
                scale = OneIfZero(sc.worldScale);
            }

            Vector3 oldPos = instance.transform.position;
            Vector3 oldScale = instance.transform.localScale;
            Vector3 newScale = new Vector3(scale, scale, 1f);
            if (existing == null || instance.transform.localScale != newScale)
            {
                instance.transform.localScale = newScale;
            }
            instance.transform.position = pos;

            // The views center their own content.
            if (screen) CenterViews(instance, pos);

            // Keep the exact old position when nothing really changed.
            if (existing != null && instance.transform.position == oldPos)
            {
                instance.transform.position = oldPos;
            }

            changed = existing == null ||
                !SameExact(instance.transform.position, oldPos) ||
                !SameExact(instance.transform.localScale, oldScale);
            return instance;
        }

        // Finds the scene instances this spec owns (root-level objects named like the
        // spec's root or its bay instances). Keeps the first prefab instance for every
        // wanted name and removes every other matching object (a bay that is gone, a
        // repeated name, or an object that is not an instance of this prefab).
        private static Dictionary<string, GameObject> SelectInstances(string rootName, string prefabPath,
            HashSet<string> desired, out bool removed)
        {
            removed = false;
            string bayPrefix = rootName + BaySuffix;
            GameObject[] all = UnityEngine.Object.FindObjectsByType<GameObject>(
                FindObjectsInactive.Include, FindObjectsSortMode.InstanceID);

            Dictionary<string, GameObject> kept = new Dictionary<string, GameObject>();
            List<GameObject> matching = new List<GameObject>();
            for (int i = 0; i < all.Length; i++)
            {
                GameObject g = all[i];
                if (g == null || g.transform.parent != null) continue;
                if (!(g.name == rootName || g.name.StartsWith(bayPrefix, StringComparison.Ordinal))) continue;
                matching.Add(g);
                if (desired.Contains(g.name) && !kept.ContainsKey(g.name) &&
                    PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(g) == prefabPath)
                {
                    kept[g.name] = g;
                }
            }
            for (int i = 0; i < matching.Count; i++)
            {
                if (!kept.ContainsValue(matching[i]))
                {
                    UnityEngine.Object.DestroyImmediate(matching[i]);
                    removed = true;
                }
            }
            return kept;
        }

        // The station component of the scene, or a new object with it when there is none.
        private static Component GetStation(Type stationType, out bool created)
        {
            created = false;
            Component station = FindStation(stationType);
            if (station == null)
            {
                GameObject st = new GameObject(stationType.Name);
                station = st.AddComponent(stationType);
                created = true;
            }
            return station;
        }

        private static string ReferencedTypeName(SerializedProperty prop)
        {
            string t = prop.type ?? "";
            int a = t.IndexOf('<');
            int b = t.LastIndexOf('>');
            if (a < 0 || b <= a) return "";
            return t.Substring(a + 1, b - a - 1).TrimStart('$');
        }

        /// <summary>
        /// Sets a field of the station component, by field name, through
        /// SerializedObject. A field of type GameObject gets the instance's object;
        /// a field of a component type gets the component of that type on the
        /// instance. Returns true when the field was changed. A missing field, a
        /// field that is not a reference, or a missing component stops the build.
        /// </summary>
        public static bool ConnectStationField(Component station, string field, GameObject instance, string specPath)
        {
            SerializedObject so = new SerializedObject(station);
            SerializedProperty prop = so.FindProperty(field);
            if (prop == null) throw Fail(specPath, station.GetType().Name + " has no field " + field);
            if (prop.propertyType != SerializedPropertyType.ObjectReference)
            {
                throw Fail(specPath, station.GetType().Name + "." + field + " is not an object reference");
            }

            string typeName = ReferencedTypeName(prop);
            UnityEngine.Object value;
            if (typeName == "GameObject")
            {
                value = instance;
            }
            else
            {
                Type type = FindComponentType(typeName);
                if (type == null) throw Fail(specPath, station.GetType().Name + "." + field + ": unknown field type " + typeName);
                value = instance.GetComponent(type);
                if (value == null)
                {
                    throw Fail(specPath, "the prefab root has no " + typeName + " to connect to " + field);
                }
            }
            if (prop.objectReferenceValue != value)
            {
                prop.objectReferenceValue = value;
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(station);
                return true;
            }
            return false;
        }

        private static int CountSceneObjects()
        {
            return UnityEngine.Object.FindObjectsByType<GameObject>(
                FindObjectsInactive.Include, FindObjectsSortMode.None).Length;
        }

        // Full path of the screenshot file in the temp folder outside the project.
        private static string ShotPath(string fileName)
        {
            string dir = Path.Combine(Path.GetTempPath(), Project.ShotFolder);
            return Path.GetFullPath(Path.Combine(dir, fileName));
        }

        /// <summary>The builder's own source file (Assets/Editor/SpecBuilder/PrefabSpecBuilder.cs).</summary>
        public static string BuilderSourceFile()
        {
            return Path.Combine(Application.dataPath, "Editor/SpecBuilder/PrefabSpecBuilder.cs");
        }

        /// <summary>
        /// The files a screenshot depends on: the project's data files
        /// (IBuilderProject.DataFiles) and the builder's own source (a change in how
        /// the builder shows a sample must retake the shots). Used to retake a shot
        /// when any is newer.
        /// </summary>
        public static string[] DataFiles()
        {
            List<string> files = new List<string>(Project.DataFiles());
            string source = BuilderSourceFile();
            if (File.Exists(source)) files.Add(source);
            return files.ToArray();
        }

        /// <summary>
        /// Every file a shot of the given scene depends on: the data files (see
        /// DataFiles), the scene file, and the project's prefabs and view scripts
        /// (IBuilderProject.ViewFiles). A change in any of them, even one made by
        /// another spec, retakes the shot. This only decides when a shot is taken.
        /// </summary>
        public static string[] ShotDependencies(string scenePath)
        {
            List<string> files = new List<string>(DataFiles());
            if (!string.IsNullOrEmpty(scenePath))
            {
                string scene = Path.GetFullPath(scenePath);
                if (File.Exists(scene)) files.Add(scene);
            }
            files.AddRange(Project.ViewFiles());
            return files.ToArray();
        }

        /// <summary>
        /// True when the shot file is missing, or any of the given files was written
        /// after it. A stale shot may show old text (for example raw [key] text).
        /// </summary>
        public static bool ShotIsStale(string shotPath, string[] dataFiles)
        {
            if (!File.Exists(shotPath)) return true;
            DateTime shotTime = File.GetLastWriteTimeUtc(shotPath);
            if (dataFiles == null) return false;
            for (int i = 0; i < dataFiles.Length; i++)
            {
                if (File.Exists(dataFiles[i]) && File.GetLastWriteTimeUtc(dataFiles[i]) > shotTime) return true;
            }
            return false;
        }

        /// <summary>
        /// Refreshes every text element (TextKeyView) in the open scene, hidden
        /// objects included, from the project's texts. Text elements that no view
        /// fills itself (labels in a hidden panel, for example) then show their
        /// text and not the raw [key]. Returns how many were refreshed.
        /// </summary>
        public static int RefreshAllTexts()
        {
            TextKeyView[] views = UnityEngine.Object.FindObjectsByType<TextKeyView>(
                FindObjectsInactive.Include, FindObjectsSortMode.None);
            int count = 0;
            for (int i = 0; i < views.Length; i++)
            {
                if (views[i] == null) continue;
                views[i].Refresh();
                count++;
            }
            return count;
        }

        /// <summary>
        /// Shows how the builder's text fill works for one key, for tests. It makes
        /// a text element the way the builder does (before any content is loaded),
        /// optionally hides it like a closed panel, then, when contentLoaded is true,
        /// has the project load its texts (BeginSamples) and runs RefreshAllTexts.
        /// Returns the text the element shows. The texts are emptied afterwards.
        /// </summary>
        public static string FillTextSample(string textKey, bool contentLoaded, bool hidden)
        {
            GameObject go = new GameObject("SampleText_" + textKey);
            try
            {
                Project.ClearTexts();
                SpecObject o = new SpecObject();
                o.name = go.name;
                o.textKey = textKey;
                ApplyText(go, o, "sample");
                go.SetActive(!hidden);

                if (contentLoaded)
                {
                    string problem = Project.BeginSamples();
                    if (problem != null) throw new InvalidOperationException(problem);
                }
                RefreshAllTexts();
                return go.GetComponent<TextMesh>().text;
            }
            finally
            {
                Project.ClearTexts();
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        /// <summary>
        /// Every ISampleView in the open scene (hidden objects too), in name order.
        /// </summary>
        public static List<ISampleView> SceneSampleViews()
        {
            MonoBehaviour[] all = UnityEngine.Object.FindObjectsByType<MonoBehaviour>(
                FindObjectsInactive.Include, FindObjectsSortMode.None);
            List<MonoBehaviour> found = new List<MonoBehaviour>();
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] != null && all[i] is ISampleView) found.Add(all[i]);
            }
            found.Sort((a, b) =>
            {
                int byName = string.CompareOrdinal(a.name, b.name);
                return byName != 0 ? byName : a.GetInstanceID().CompareTo(b.GetInstanceID());
            });
            List<ISampleView> result = new List<ISampleView>();
            for (int i = 0; i < found.Count; i++) result.Add((ISampleView)found[i]);
            return result;
        }

        /// <summary>
        /// Asks views to show their sample. Every view that is not a subject is
        /// called first, in list order, each with its own seed (2, 3, ...), then every
        /// subject, each with seed 1. The dialog text and the values are passed on
        /// unchanged.
        /// </summary>
        public static void ShowSamples(IList<ISampleView> views, IList<ISampleView> subjects, string dialog,
            IList<SampleValue> values)
        {
            int seed = 2;
            for (int i = 0; i < views.Count; i++)
            {
                ISampleView v = views[i];
                if (v == null || subjects.Contains(v)) continue;
                v.ShowSample(new SampleRequest(seed, false, dialog, values));
                seed++;
            }
            for (int i = 0; i < subjects.Count; i++)
            {
                if (subjects[i] == null) continue;
                subjects[i].ShowSample(new SampleRequest(1, true, dialog, values));
            }
        }

        // changed comes in as "the prefab or a sprite changed" and goes out as
        // "anything in this spec changed" (the scene included).
        private static void PlaceInScene(PrefabSpec spec, string specPath, ref bool changed, out bool photographed)
        {
            photographed = false;
            SpecScene sc = spec.scene;
            if (!File.Exists(sc.path)) throw Fail(specPath, "scene not found: " + sc.path);

            EditorSceneManager.OpenScene(sc.path, OpenSceneMode.Single);
            bool sceneChanged = false;

            // Anchors are read first: a missing one stops the build before any change.
            // A missing anchor root instance is added under the station object (a scene change).
            bool stationAdded;
            Dictionary<int, Transform> anchors = LoadAnchors(sc, specPath, out stationAdded);
            if (stationAdded) sceneChanged = true;

            Camera cam = Camera.main;
            if (cam == null) cam = UnityEngine.Object.FindFirstObjectByType<Camera>();
            if (cam == null)
            {
                GameObject camGo = new GameObject("Main Camera");
                camGo.tag = "MainCamera";
                camGo.transform.position = new Vector3(0f, 0f, -10f);
                cam = camGo.AddComponent<Camera>();
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.08f, 0.09f, 0.11f);
                sceneChanged = true;
            }
            if (!cam.orthographic)
            {
                cam.orthographic = true;
                cam.orthographicSize = 5f;
                sceneChanged = true;
            }

            bool hasBays = sc.bays != null && sc.bays.Length > 0;
            bool anyRectBay = false;
            if (hasBays)
            {
                for (int i = 0; i < sc.bays.Length; i++)
                {
                    if (string.IsNullOrEmpty(sc.bays[i].anchor)) anyRectBay = true;
                }
            }
            bool screenPlacement = hasBays ? anyRectBay : sc.rectW > 0f;
            if (screenPlacement)
            {
                if (sc.refWidth <= 0f || sc.refHeight <= 0f || sc.contentHeight <= 0f)
                {
                    throw Fail(specPath, "scene: refWidth, refHeight and contentHeight must be more than 0");
                }
                // The edit-mode camera has the aspect of the editor window. Use the
                // reference screen's shape so the placement matches the game view.
                cam.aspect = sc.refWidth / sc.refHeight;
            }

            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(spec.prefabPath);
            if (prefab == null) throw Fail(specPath, "prefab could not be loaded: " + spec.prefabPath);

            // Keep the instances that are already there, remove the ones the spec no
            // longer lists, add the missing ones.
            HashSet<string> desired = new HashSet<string>();
            if (hasBays)
            {
                for (int i = 0; i < sc.bays.Length; i++) desired.Add(InstanceName(spec.root.name, sc.bays[i].bay));
            }
            else
            {
                desired.Add(spec.root.name);
            }
            bool removedAny;
            Dictionary<string, GameObject> kept = SelectInstances(spec.root.name, spec.prefabPath, desired,
                out removedAny);
            if (removedAny) sceneChanged = true;

            List<GameObject> instances = new List<GameObject>();
            List<string> fields = new List<string>();
            List<string> stationTypes = new List<string>();
            bool placedChanged;
            if (hasBays)
            {
                for (int i = 0; i < sc.bays.Length; i++)
                {
                    SpecBay b = sc.bays[i];
                    string instanceName = InstanceName(spec.root.name, b.bay);
                    GameObject existing;
                    kept.TryGetValue(instanceName, out existing);
                    Transform anchor;
                    anchors.TryGetValue(b.bay, out anchor);
                    instances.Add(PlaceOne(prefab, existing, instanceName, cam, sc,
                        b.rectX, b.rectY, b.rectW, b.rectH, true, anchor, out placedChanged));
                    if (placedChanged) sceneChanged = true;

                    // Connected only when the entry names a field.
                    fields.Add(b.stationField ?? "");
                    stationTypes.Add(StationTypeFor(sc, b));
                }
            }
            else
            {
                GameObject existing;
                kept.TryGetValue(spec.root.name, out existing);
                instances.Add(PlaceOne(prefab, existing, spec.root.name, cam, sc,
                    sc.rectX, sc.rectY, sc.rectW, sc.rectH, sc.rectW > 0f, null, out placedChanged));
                if (placedChanged) sceneChanged = true;
                fields.Add(sc.stationField ?? "");
                stationTypes.Add(sc.station_component ?? "");
            }

            Dictionary<string, Component> stations = new Dictionary<string, Component>();
            for (int i = 0; i < instances.Count; i++)
            {
                if (string.IsNullOrEmpty(fields[i])) continue;
                Component station;
                if (!stations.TryGetValue(stationTypes[i], out station))
                {
                    bool created;
                    station = GetStation(FindComponentType(stationTypes[i]), out created);
                    if (created) sceneChanged = true;
                    stations[stationTypes[i]] = station;
                }
                if (ConnectStationField(station, fields[i], instances[i], specPath)) sceneChanged = true;
            }

            GameObject first = instances[0];

            // UI buttons need an event system in the scene.
            if (first.GetComponentsInChildren<Canvas>(true).Length > 0)
            {
                int objectsBefore = CountSceneObjects();
                UiParts.EnsureEventSystem();
                if (CountSceneObjects() != objectsBefore) sceneChanged = true;
            }

            if (sceneChanged)
            {
                EditorSceneManager.MarkSceneDirty(first.scene);
                EditorSceneManager.SaveScene(first.scene);
                changed = true;
            }
            else
            {
                Debug.Log("UNCHANGED: " + sc.path);
            }
            Debug.Log("MADE: " + sc.path);

            bool requested = !string.IsNullOrEmpty(sc.screenshot);
            // An earlier shot counts only when it is newer than every file the picture
            // depends on: data files, the builder's source, the scene, the prefabs and
            // the view scripts. So a change made by another spec sharing the scene or
            // a change in a project text gives a new shot.
            bool shotCurrent = requested && !ShotIsStale(ShotPath(sc.screenshot), ShotDependencies(sc.path));
            if (ScreenshotDecision.ShouldPhotograph(requested, changed, shotCurrent))
            {
                ISampleView[] subjects = first.GetComponents<ISampleView>();
                if (subjects.Length == 0)
                {
                    throw Fail(specPath, "a screenshot needs a component that implements ISampleView on the prefab root");
                }
                bool refSize = sc.refWidth > 0f && sc.refHeight > 0f && (screenPlacement || AnyAnchor(sc));
                int w = refSize ? Mathf.RoundToInt(sc.refWidth) : 1280;
                int h = refSize ? Mathf.RoundToInt(sc.refHeight) : 720;
                TakeScreenshot(subjects, cam, sc.screenshot, sc.sampleDialog, SampleValues(sc, specPath),
                    w, h, specPath);
                photographed = true;
            }

            if (screenPlacement) cam.ResetAspect();

            // Load the saved scene again, so the shown sample state is dropped and
            // never carried into the next build.
            EditorSceneManager.OpenScene(sc.path, OpenSceneMode.Single);
        }

        // Done after the scene is saved: showing the sample changes the scene, and
        // that must not end up in the scene file.
        private static void TakeScreenshot(ISampleView[] subjects, Camera cam, string fileName, string dialog,
            SampleValue[] values, int w, int h, string specPath)
        {
            // The project loads its sample data and texts once for this shot. Text
            // elements read the project's texts; in batch mode nothing else sets them.
            string problem = Project.BeginSamples();
            if (problem != null) throw Fail(specPath, "the sample data could not be loaded: " + problem);

            // The text elements were filled when the prefab was built, before the
            // texts were loaded. Fill all of them again now, hidden panels included,
            // so labels no view fills itself show their text.
            RefreshAllTexts();

            // Every view in the scene shows its own sample. Subjects come last.
            ShowSamples(SceneSampleViews(), new List<ISampleView>(subjects), dialog ?? "", values);

            RenderTexture rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
            RenderTexture oldTarget = cam.targetTexture;
            RenderTexture oldActive = RenderTexture.active;

            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();

            cam.targetTexture = oldTarget;
            RenderTexture.active = oldActive;
            UnityEngine.Object.DestroyImmediate(rt);

            string full = ShotPath(fileName);
            Directory.CreateDirectory(Path.GetDirectoryName(full));
            File.WriteAllBytes(full, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            Debug.Log("SCREENSHOT: " + full);
        }
    }
}
