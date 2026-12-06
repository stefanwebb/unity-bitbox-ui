using System.Collections;
using BitboxUI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Dev only (not part of the package): plays a scripted tour of Bitbox UI for the announcement video.
/// Every segment is built with the package's own API. Sets <see cref="Finished"/> when done.
/// </summary>
public class ShowcaseDirector : MonoBehaviour
{
    public static bool Finished;

    [SerializeField] PixelCanvas canvas;
    [SerializeField] Camera worldCamera;
    [SerializeField] GameObject dialogPrefab, noticePrefab, rpgPrefab;
    [SerializeField] GameObject[] stylePrefabs;
    [SerializeField] string[] styleLines;
    [SerializeField] Transform adventurer;
    [SerializeField] SpriteRenderer adventurerSprite;
    [SerializeField] GameObject ground;
    [Tooltip("Screenshots of the docs site at 4x the canvas scale: home, quickstart, then a tall page to scroll.")]
    [SerializeField] Sprite[] docsPages;

    static readonly Color Gold = new Color32(242, 179, 61, 255), Navy = new Color32(20, 24, 46, 255);
    static readonly Color Cream = new Color32(244, 239, 227, 255), Yellow = new Color32(255, 214, 90, 255);

    RectTransform Display => canvas.Display;

    void Awake() => Finished = false;

    // One sprite pixel = one canvas pixel: 16 pixels per unit, so the camera shows Display height / 16 units.
    void LateUpdate()
    {
        if (worldCamera && canvas && canvas.DisplaySize.y > 0) worldCamera.orthographicSize = canvas.DisplaySize.y / 32f;
    }

    IEnumerator Start()
    {
        ground.SetActive(false);
        adventurer.gameObject.SetActive(false);
        yield return Thumbnail();
        yield return new WaitForSeconds(0.2f);
        yield return Docking();
        yield return Styles();
        yield return Streaming();
        yield return Speech();
        yield return TextInput();
        yield return Docs();
        yield return Outro();
        Finished = true;
    }

    PixelDialog Spawn(GameObject prefab, string objectName)
    {
        var go = Instantiate(prefab, Display);
        go.name = objectName;
        var dialog = go.GetComponent<PixelDialog>();
        dialog.SuspendGame = false;   // keep the scene moving for the video
        return dialog;
    }

    PixelBox TitleCard(string name, int y)
    {
        var box = canvas.CreateBox(HAlign.Center, VAlign.Middle, 0, y, 236, 0, 2, Gold, Navy, 6, Display, name);
        box.CornerRadius = 5;
        box.SetShadow(3, 3);
        box.SetTitleBar("", TitleAlign.Center, Navy, 10);
        box.AddText("", Cream, 4, TextAlignmentOptions.Top);
        box.FitHeightToText(1);
        return box;
    }

    PixelText Caption(string name, int y, Color color, int scale = 1)
    {
        var text = canvas.CreateText("", 0, 0, 0, 0, color, scale, TextAlignmentOptions.Top, Display, name);
        text.Place(HAlign.Center, VAlign.Middle, 0, y, 360, 12 * scale + 2);
        return text;
    }

    /// <summary>
    /// The first frame, fully shown from frame one so platforms that preview the first frame get a good
    /// thumbnail: title, tagline, three styled dialogs and speech above the adventurer, all real.
    /// </summary>
    IEnumerator Thumbnail()
    {
        var title = canvas.CreateText("Bitbox UI", 0, 0, 0, 0, Cream, 5, TextAlignmentOptions.Top, Display, "ThumbTitle");
        title.Place(HAlign.Center, VAlign.Top, 0, 4, 440, 62);
        var tagline = canvas.CreateText("Crisp pixel-art UI for Unity", 0, 0, 0, 0, Gold, 2, TextAlignmentOptions.Top, Display, "ThumbTagline");
        tagline.Place(HAlign.Center, VAlign.Top, 0, 64, 440, 26);

        var left = ThumbnailDialog(stylePrefabs[3], HAlign.Left, "The stars are out over the old watchtower.");
        var middle = ThumbnailDialog(stylePrefabs[0], HAlign.Center, "A cold wind sweeps the empty square.");
        var right = ThumbnailDialog(stylePrefabs[1], HAlign.Right, "The map is torn, but the pass is clear.");

        ground.SetActive(true);
        adventurer.gameObject.SetActive(true);
        Vector3 start = adventurer.position;
        adventurer.position = new Vector3(0f, start.y, start.z);
        var speech = canvas.CreateBox(HAlign.Center, VAlign.Bottom, 0, 0, 200, 0, 0, null, null, 1, Display, "ThumbSpeech");
        speech.AddText("Speech that follows characters!", Yellow, 1, TextAlignmentOptions.Top);
        speech.FitHeightToText(1);
        var follow = speech.gameObject.AddComponent<PixelFollow>();
        follow.Gap = 3;
        follow.MaxWidth = 200;
        follow.Follow(adventurer, new Vector3(0f, 1.5f, 0f));

        yield return new WaitForSeconds(1.8f);
        left.Close(); middle.Close(); right.Close();
        Destroy(title.gameObject); Destroy(tagline.gameObject); Destroy(speech.gameObject);
        adventurer.position = start;
        ground.SetActive(false);
        adventurer.gameObject.SetActive(false);
        yield return new WaitForSeconds(0.6f);
        Destroy(left.gameObject); Destroy(middle.gameObject); Destroy(right.gameObject);
    }

    /// <summary>A style prefab placed in a row of three (not docked), already fully shown.</summary>
    PixelDialog ThumbnailDialog(GameObject prefab, HAlign h, string message)
    {
        var dialog = Spawn(prefab, prefab.name + " (thumbnail)");
        dialog.GetComponent<PixelDock>().enabled = false;
        dialog.GetComponent<PixelBox>().Place(h, VAlign.Top, h == HAlign.Center ? 0 : 10, 100, 146, 0);
        dialog.Open(message);
        if (dialog.TryGetComponent(out PixelBoxAnimator anim)) anim.SetShownImmediate(true);
        return dialog;
    }

    IEnumerator Docking()
    {
        var top = Spawn(dialogPrefab, "Top");
        top.GetComponent<PixelDock>().Position = DockPosition.Top;
        var middle = Spawn(noticePrefab, "Middle");
        var bottom = Spawn(rpgPrefab, "Bottom");
        top.Open("Dock dialogs to the top of the screen,");
        yield return new WaitForSeconds(1.1f);
        middle.Open("the middle,");
        yield return new WaitForSeconds(1.1f);
        bottom.Title = "Narrator";
        bottom.Open("or the bottom, like a classic RPG text box that types itself out.");
        yield return new WaitForSeconds(3.6f);
        top.Close(); middle.Close(); bottom.Close();
        yield return new WaitForSeconds(0.6f);
        Destroy(top.gameObject); Destroy(middle.gameObject); Destroy(bottom.gameObject);
    }

    IEnumerator Styles()
    {
        for (int i = 0; i < stylePrefabs.Length; i++)
        {
            var dialog = Spawn(stylePrefabs[i], stylePrefabs[i].name);
            dialog.Open(styleLines[i]);
            yield return new WaitForSeconds(1.5f);
            dialog.Close();
            yield return new WaitForSeconds(0.3f);
            Destroy(dialog.gameObject, 0.5f);
        }
    }

    IEnumerator Streaming()
    {
        var dialog = Spawn(rpgPrefab, "Assistant");
        dialog.Title = "Assistant";
        dialog.Open("");
        const string reply = "Streaming a reply from a language model? Append each piece as it arrives. The box " +
                             "types it out, grows a line at a time, then scrolls to keep the newest line in view, " +
                             "however long the answer gets.";
        string[] words = reply.Split(' ');
        var rng = new System.Random(7);
        yield return new WaitForSeconds(0.3f);
        for (int i = 0; i < words.Length;)
        {
            int n = Mathf.Min(rng.Next(1, 4), words.Length - i);
            dialog.Append((i == 0 ? "" : " ") + string.Join(" ", words, i, n));
            i += n;
            yield return new WaitForSeconds(0.08f + (float)rng.NextDouble() * 0.16f);
        }
        while (dialog.Typewriter.IsTyping) yield return null;
        yield return new WaitForSeconds(1.6f);
        dialog.Close();
        yield return new WaitForSeconds(0.5f);
        Destroy(dialog.gameObject);
    }

    IEnumerator Speech()
    {
        ground.SetActive(true);
        adventurer.gameObject.SetActive(true);
        float baseY = adventurer.position.y, x = -9f;
        const float ppu = 16f;

        var box = canvas.CreateBox(HAlign.Center, VAlign.Bottom, 0, 0, 160, 0, 0, null, null, 1, Display, "Speech");
        var text = box.AddText("", Yellow, 1, TextAlignmentOptions.Top);
        box.FitHeightToText(1);
        var follow = box.gameObject.AddComponent<PixelFollow>();
        follow.Mode = PixelFollow.FollowMode.PinY;
        follow.Gap = 3;
        follow.MaxWidth = 160;
        follow.Follow(adventurer, new Vector3(0f, 1.5f, 0f));

        string[] lines = { "Speech can follow your characters around,", "just the text, LucasArts style." };
        int line = -1;
        float start = Time.time, next = 0f;
        while (Time.time - start < 6.8f)
        {
            x += 2.2f * Time.deltaTime;
            float bob = Mathf.FloorToInt(Time.time * 4f) % 2 / ppu;
            adventurer.position = new Vector3(Mathf.Round(x * ppu) / ppu, baseY + bob, 0f);
            if (Time.time >= next && line < lines.Length - 1)
            {
                text.Value = lines[++line];
                next = Time.time + 3.4f;
            }
            yield return null;
        }
        Destroy(box.gameObject);
        ground.SetActive(false);
        adventurer.gameObject.SetActive(false);
    }

    IEnumerator TextInput()
    {
        var box = canvas.CreateBox(HAlign.Center, VAlign.Middle, 0, 0, 240, 0, 1, Navy, Cream, 3, Display, "Input Box");
        box.SetTitleBar("Input", TitleAlign.Left, Cream);
        box.SetShadow();
        box.AddText("", Navy);
        box.FitHeightToText(1, 1);
        box.gameObject.SetActive(false);
        box.gameObject.AddComponent<PixelBoxAnimator>();
        var input = box.gameObject.AddComponent<PixelTextInput>();
        input.SuspendGame = false;

        const string typed = "Text input, typed in the pixel font";
        input.Open(typed.Substring(0, 1));
        yield return new WaitForSeconds(0.35f);
        for (int i = 2; i <= typed.Length; i++)
        {
            input.Open(typed.Substring(0, i));
            yield return new WaitForSeconds(0.07f);
        }
        yield return new WaitForSeconds(1.0f);
        input.Submit();
        yield return new WaitForSeconds(0.6f);
        Destroy(box.gameObject);
    }

    IEnumerator Docs()
    {
        var caption = canvas.CreateText("", 0, 0, 0, 0, Gold, 2, TextAlignmentOptions.Top, Display, "DocsCaption");
        caption.Place(HAlign.Center, VAlign.Top, 0, 8, 400, 26);
        var ctw = caption.gameObject.AddComponent<PixelTypewriter>();
        ctw.CharactersPerSecond = 30;
        ctw.Play("Full documentation");

        // A pixel "browser window": the address in the title bar, the page 1:1 in screen pixels below it.
        var box = canvas.CreateBox(HAlign.Center, VAlign.Middle, 0, 16, 400, 200, 1, Cream, Navy, 0, Display, "Browser");
        box.SetTitleBar("bitbox-ui.mintlify.site", TitleAlign.Center, Navy, 12);
        box.SetShadow(3, 3);
        box.Content.gameObject.AddComponent<RectMask2D>();
        var pageGo = new GameObject("Page", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        var page = (RectTransform)pageGo.transform;
        page.SetParent(box.Content, false);
        page.anchorMin = page.anchorMax = page.pivot = new Vector2(0f, 1f);
        var image = pageGo.GetComponent<Image>();
        image.raycastTarget = false;
        var anim = box.gameObject.AddComponent<PixelBoxAnimator>();

        void Show(Sprite sprite)
        {
            image.sprite = sprite;
            page.sizeDelta = sprite.rect.size / 4f;   // 4 screen pixels per canvas pixel at 1080p
            page.anchoredPosition = Vector2.zero;
        }

        Show(docsPages[0]);
        yield return new WaitForSeconds(2.1f);
        Show(docsPages[1]);
        yield return new WaitForSeconds(1.7f);
        Show(docsPages[2]);
        yield return new WaitForSeconds(0.6f);
        float travel = page.sizeDelta.y - box.Content.rect.height;
        for (float t = 0f; t < 1f; t += Time.deltaTime / 3f)
        {
            float eased = t * t * (3f - 2f * t);
            page.anchoredPosition = new Vector2(0f, Mathf.Round(travel * eased));
            yield return null;
        }
        page.anchoredPosition = new Vector2(0f, Mathf.Round(travel));
        yield return new WaitForSeconds(0.7f);
        anim.Hide();
        Destroy(caption.gameObject);
        yield return new WaitForSeconds(0.5f);
        Destroy(box.gameObject);
    }

    IEnumerator Outro()
    {
        var box = TitleCard("Outro", -18);
        box.gameObject.AddComponent<PixelBoxAnimator>();
        box.Content.GetComponentInChildren<PixelText>().Value = "Bitbox UI";
        yield return new WaitForSeconds(0.5f);
        Caption("Where", 30, Gold).Value = "On the Unity Asset Store and GitHub";
        Caption("Url", 44, Cream).Value = "github.com/stefanwebb/unity-bitbox-ui";
        yield return new WaitForSeconds(3.5f);
    }
}
