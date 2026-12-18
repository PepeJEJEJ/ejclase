using System.Collections.Generic;
using Playground.Attributes;
using UnityEngine;
using UnityEngine.InputSystem;

public class SpaceShooterGame : MonoBehaviour
{
    [SerializeField] private Sprite asteroidSprite;
    [SerializeField] private Sprite bulletSprite;

    private sealed class Asteroid
    {
        public GameObject gameObject;
        public Vector2 velocity;
        public List<Vector2[]> collisionPaths;
    }

    private sealed class Projectile
    {
        public GameObject gameObject;
        public Vector2 velocity;
    }

    private sealed class FlameVisual
    {
        public Mesh mesh;
        public Vector3[] baseVertices;
        public int tipIndex;
        public float phase;
    }

    private readonly List<Asteroid> asteroids = new List<Asteroid>();
    private readonly List<Projectile> projectiles = new List<Projectile>();
    private readonly List<FlameVisual> flameVisuals = new List<FlameVisual>();
    private Transform ship;
    private HealthSystemAttribute healthSystem;
    private SpriteRenderer shipRenderer;
    private Camera gameCamera;
    private Vector2 facingDirection = Vector2.up;
    private float nextShotTime;
    private float nextAsteroidTime;
    private float invulnerableUntil;
    private int health = 3;
    private bool gameOver;
    private bool flameThrusting;
    private float flameAnimationTime;

    private void Start()
    {
        gameCamera = Camera.main;
        GameObject shipObject = GameObject.Find("SpaceshipBlue");
        if (gameCamera == null || shipObject == null)
        {
            Debug.LogError("SpaceShooterGame requires a Main Camera and a SpaceshipBlue object.");
            enabled = false;
            return;
        }

        if (asteroidSprite == null || bulletSprite == null)
        {
            Debug.LogError("SpaceShooterGame requires asteroid and bullet sprites.");
            enabled = false;
            return;
        }

        ship = shipObject.transform;
        healthSystem = shipObject.GetComponent<HealthSystemAttribute>();
        if (healthSystem != null) health = healthSystem.health;

        ship.localScale = Vector3.one * 0.25f;
        shipRenderer = shipObject.GetComponent<SpriteRenderer>();
        if (shipRenderer != null) shipRenderer.sortingOrder = 5;
        gameCamera.orthographicSize = 6f;
        CreateEngineFlame(shipObject.transform);

        nextAsteroidTime = Time.time + 0.5f;
    }

    private void Update()
    {
        if (gameOver) return;

        Keyboard keyboard = Keyboard.current;
        if (keyboard == null)
        {
            SetFlameThrusting(false);
            return;
        }

        Vector2 movement = Vector2.zero;
        if (keyboard.leftArrowKey.isPressed || keyboard.aKey.isPressed) movement.x -= 1f;
        if (keyboard.rightArrowKey.isPressed || keyboard.dKey.isPressed) movement.x += 1f;
        if (keyboard.downArrowKey.isPressed || keyboard.sKey.isPressed) movement.y -= 1f;
        if (keyboard.upArrowKey.isPressed || keyboard.wKey.isPressed) movement.y += 1f;

        if (movement.sqrMagnitude > 1f) movement.Normalize();
        SetFlameThrusting(movement.sqrMagnitude > 0f);
        AnimateFlame();
        if (movement.sqrMagnitude > 0f)
        {
            facingDirection = movement;
            ship.position += (Vector3)(movement * (5f * Time.deltaTime));
            ship.rotation = Quaternion.Euler(
                0f, 0f, Mathf.Atan2(facingDirection.y, facingDirection.x) * Mathf.Rad2Deg - 90f);
            KeepShipInView();
        }

        if (keyboard.spaceKey.isPressed && Time.time >= nextShotTime)
        {
            FireProjectile();
            nextShotTime = Time.time + 0.22f;
        }

        if (Time.time >= nextAsteroidTime)
        {
            SpawnAsteroid();
            nextAsteroidTime = Time.time + Random.Range(0.9f, 1.5f);
        }

        UpdateProjectiles();
        UpdateAsteroids();
    }

    private void KeepShipInView()
    {
        Vector3 position = ship.position;
        Vector3 bottomLeft = gameCamera.ViewportToWorldPoint(new Vector3(0f, 0f, -gameCamera.transform.position.z));
        Vector3 topRight = gameCamera.ViewportToWorldPoint(new Vector3(1f, 1f, -gameCamera.transform.position.z));
        position.x = Mathf.Clamp(position.x, bottomLeft.x + 0.45f, topRight.x - 0.45f);
        position.y = Mathf.Clamp(position.y, bottomLeft.y + 0.45f, topRight.y - 0.45f);
        ship.position = position;
    }

    private void FireProjectile()
    {
        GameObject projectileObject = new GameObject("Laser");
        projectileObject.transform.position = ship.position + (Vector3)(facingDirection * 0.55f);
        projectileObject.transform.rotation = Quaternion.Euler(
            0f, 0f, Mathf.Atan2(facingDirection.y, facingDirection.x) * Mathf.Rad2Deg - 90f);

        SpriteRenderer renderer = projectileObject.AddComponent<SpriteRenderer>();
        renderer.sprite = bulletSprite;
        renderer.color = new Color(0.35f, 0.9f, 1f);
        renderer.sortingOrder = 6;
        projectileObject.transform.localScale = Vector3.one * 0.45f;

        projectiles.Add(new Projectile
        {
            gameObject = projectileObject,
            velocity = facingDirection * 9f
        });
    }

    private void SpawnAsteroid()
    {
        Vector3 bottomLeft = gameCamera.ViewportToWorldPoint(new Vector3(0f, 0f, -gameCamera.transform.position.z));
        Vector3 topRight = gameCamera.ViewportToWorldPoint(new Vector3(1f, 1f, -gameCamera.transform.position.z));
        int side = Random.Range(0, 4);
        Vector2 position;

        switch (side)
        {
            case 0:
                position = new Vector2(bottomLeft.x - 0.5f, Random.Range(bottomLeft.y, topRight.y));
                break;
            case 1:
                position = new Vector2(topRight.x + 0.5f, Random.Range(bottomLeft.y, topRight.y));
                break;
            case 2:
                position = new Vector2(Random.Range(bottomLeft.x, topRight.x), bottomLeft.y - 0.5f);
                break;
            default:
                position = new Vector2(Random.Range(bottomLeft.x, topRight.x), topRight.y + 0.5f);
                break;
        }

        Vector2 direction = ((Vector2)ship.position - position).normalized;
        float scale = Random.Range(0.65f, 1.05f);
        GameObject asteroidObject = new GameObject("Asteroid");
        asteroidObject.transform.position = position;
        asteroidObject.transform.localScale = Vector3.one * scale;
        asteroidObject.transform.rotation = Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));

        SpriteRenderer renderer = asteroidObject.AddComponent<SpriteRenderer>();
        renderer.sprite = asteroidSprite;
        renderer.sortingOrder = 1;

        asteroids.Add(new Asteroid
        {
            gameObject = asteroidObject,
            velocity = direction * Random.Range(1.1f, 2f),
            collisionPaths = CreateAsteroidCollisionPaths(renderer.sprite)
        });
    }

    private List<Vector2[]> CreateAsteroidCollisionPaths(Sprite sprite)
    {
        List<Vector2[]> paths = new List<Vector2[]>();
        List<Vector2> points = new List<Vector2>();

        for (int i = 0; i < sprite.GetPhysicsShapeCount(); i++)
        {
            points.Clear();
            sprite.GetPhysicsShape(i, points);
            if (points.Count >= 3) paths.Add(points.ToArray());
        }

        if (paths.Count == 0)
        {
            Bounds bounds = sprite.bounds;
            const int pointCount = 12;
            Vector2[] fallback = new Vector2[pointCount];
            for (int i = 0; i < pointCount; i++)
            {
                float angle = i * Mathf.PI * 2f / pointCount;
                fallback[i] = new Vector2(
                    Mathf.Cos(angle) * bounds.extents.x,
                    Mathf.Sin(angle) * bounds.extents.y);
            }

            paths.Add(fallback);
        }

        return paths;
    }

    private bool OverlapsAsteroid(Asteroid asteroid, Vector2 worldPosition, float padding)
    {
        Transform asteroidTransform = asteroid.gameObject.transform;
        Vector2 localPosition = asteroidTransform.InverseTransformPoint(worldPosition);

        foreach (Vector2[] path in asteroid.collisionPaths)
        {
            if (IsInsidePolygon(localPosition, path)) return true;

            for (int i = 0; i < path.Length; i++)
            {
                Vector2 start = asteroidTransform.TransformPoint(path[i]);
                Vector2 end = asteroidTransform.TransformPoint(path[(i + 1) % path.Length]);
                Vector2 closestPoint = ClosestPointOnSegment(worldPosition, start, end);
                if (Vector2.Distance(worldPosition, closestPoint) <= padding) return true;
            }
        }

        return false;
    }

    private static bool IsInsidePolygon(Vector2 point, Vector2[] polygon)
    {
        bool inside = false;
        for (int i = 0, j = polygon.Length - 1; i < polygon.Length; j = i++)
        {
            Vector2 a = polygon[i];
            Vector2 b = polygon[j];
            bool crosses = (a.y > point.y) != (b.y > point.y)
                && point.x < (b.x - a.x) * (point.y - a.y) / (b.y - a.y) + a.x;
            if (crosses) inside = !inside;
        }

        return inside;
    }

    private static Vector2 ClosestPointOnSegment(Vector2 point, Vector2 start, Vector2 end)
    {
        Vector2 segment = end - start;
        float lengthSquared = segment.sqrMagnitude;
        if (lengthSquared <= Mathf.Epsilon) return start;

        float t = Mathf.Clamp01(Vector2.Dot(point - start, segment) / lengthSquared);
        return start + segment * t;
    }

    private void CreateEngineFlame(Transform parent)
    {
        Transform oldFlame = parent.Find("P_Flame");
        if (oldFlame != null) Destroy(oldFlame.gameObject);

        Shader shader = Shader.Find("Sprites/Default");
        if (shader == null)
        {
            Debug.LogError("SpaceShooterGame could not find the Sprites/Default shader for the engine flame.");
            return;
        }

        Transform flameRoot = new GameObject("EngineFlame").transform;
        flameRoot.SetParent(parent, false);

        Material redMaterial = CreateFlameMaterial(shader, new Color(1f, 0.18f, 0.12f));
        Material orangeMaterial = CreateFlameMaterial(shader, new Color(1f, 0.58f, 0.08f));
        Material nozzleMaterial = CreateFlameMaterial(shader, new Color(0.48f, 0.5f, 0.55f));

        CreateFlameTriangle(flameRoot, "OuterFlameLeft",
            new Vector3(-0.2f, -1.58f), new Vector3(-0.04f, -1.72f),
            new Vector3(-0.42f, -2.55f), redMaterial, 2, 0f);
        CreateFlameTriangle(flameRoot, "OuterFlameCenter",
            new Vector3(-0.2f, -1.62f), new Vector3(0.2f, -1.62f),
            new Vector3(0.02f, -2.85f), redMaterial, 2, 1.4f);
        CreateFlameTriangle(flameRoot, "OuterFlameRight",
            new Vector3(0.04f, -1.72f), new Vector3(0.2f, -1.58f),
            new Vector3(0.42f, -2.55f), redMaterial, 2, 2.8f);
        CreateFlameTriangle(flameRoot, "InnerFlame",
            new Vector3(-0.12f, -1.65f), new Vector3(0.12f, -1.65f),
            new Vector3(0f, -2.35f), orangeMaterial, 3, 0.8f);
        CreateFlameRectangle(flameRoot, "EngineNozzle", 0.3f, -1.6f, -1.98f, nozzleMaterial, 4);

        foreach (FlameVisual visual in flameVisuals)
        {
            visual.mesh.MarkDynamic();
            visual.meshRenderer.enabled = false;
        }
    }

    private Material CreateFlameMaterial(Shader shader, Color color)
    {
        Material material = new Material(shader);
        material.color = color;
        return material;
    }

    private void CreateFlameTriangle(
        Transform parent,
        string objectName,
        Vector3 left,
        Vector3 right,
        Vector3 tip,
        Material material,
        int sortingOrder,
        float phase)
    {
        GameObject flameObject = new GameObject(objectName);
        flameObject.transform.SetParent(parent, false);

        Mesh mesh = new Mesh { name = objectName };
        Vector3[] vertices = { left, right, tip };
        mesh.vertices = vertices;
        mesh.triangles = new[] { 0, 1, 2 };
        mesh.RecalculateBounds();

        MeshFilter filter = flameObject.AddComponent<MeshFilter>();
        filter.sharedMesh = mesh;
        MeshRenderer renderer = flameObject.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.sortingOrder = sortingOrder;
        if (shipRenderer != null) renderer.sortingLayerID = shipRenderer.sortingLayerID;

        flameVisuals.Add(new FlameVisual
        {
            mesh = mesh,
            meshRenderer = renderer,
            baseVertices = vertices,
            tipIndex = 2,
            phase = phase
        });
    }

    private void CreateFlameRectangle(
        Transform parent,
        string objectName,
        float halfWidth,
        float top,
        float bottom,
        Material material,
        int sortingOrder)
    {
        GameObject nozzleObject = new GameObject(objectName);
        nozzleObject.transform.SetParent(parent, false);

        Mesh mesh = new Mesh { name = objectName };
        mesh.vertices = new[]
        {
            new Vector3(-halfWidth, top),
            new Vector3(halfWidth, top),
            new Vector3(halfWidth, bottom),
            new Vector3(-halfWidth, bottom)
        };
        mesh.triangles = new[] { 0, 2, 1, 0, 3, 2 };
        mesh.RecalculateBounds();

        MeshFilter filter = nozzleObject.AddComponent<MeshFilter>();
        filter.sharedMesh = mesh;
        MeshRenderer renderer = nozzleObject.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.sortingOrder = sortingOrder;
        if (shipRenderer != null) renderer.sortingLayerID = shipRenderer.sortingLayerID;
        renderer.enabled = false;
        flameVisuals.Add(new FlameVisual { mesh = mesh, meshRenderer = renderer });
    }

    private void AnimateFlame()
    {
        if (!flameThrusting) return;

        flameAnimationTime += Time.deltaTime;
        foreach (FlameVisual visual in flameVisuals)
        {
            if (visual.tipIndex == 0) continue;

            Vector3[] vertices = visual.baseVertices;
            Vector3 tip = vertices[visual.tipIndex];
            float flicker = Mathf.Sin(flameAnimationTime * 19f + visual.phase);
            tip.x += flicker * 0.1f;
            tip.y -= (flicker + 1f) * 0.11f;
            vertices[visual.tipIndex] = tip;
            visual.mesh.vertices = vertices;
            visual.mesh.RecalculateBounds();
        }
    }

    private void SetFlameThrusting(bool isThrusting)
    {
        if (flameThrusting == isThrusting) return;

        flameThrusting = isThrusting;
        foreach (FlameVisual visual in flameVisuals)
            visual.meshRenderer.enabled = flameThrusting;
    }

    private void UpdateProjectiles()
    {
        Vector3 bottomLeft = gameCamera.ViewportToWorldPoint(new Vector3(0f, 0f, -gameCamera.transform.position.z));
        Vector3 topRight = gameCamera.ViewportToWorldPoint(new Vector3(1f, 1f, -gameCamera.transform.position.z));

        for (int i = projectiles.Count - 1; i >= 0; i--)
        {
            Projectile projectile = projectiles[i];
            projectile.gameObject.transform.position += (Vector3)(projectile.velocity * Time.deltaTime);
            Vector2 position = projectile.gameObject.transform.position;

            bool hitAsteroid = false;
            for (int j = asteroids.Count - 1; j >= 0; j--)
            {
                Asteroid asteroid = asteroids[j];
                if (OverlapsAsteroid(asteroid, position, 0.08f))
                {
                    Destroy(asteroid.gameObject);
                    asteroids.RemoveAt(j);
                    hitAsteroid = true;
                    break;
                }
            }

            if (hitAsteroid || position.x < bottomLeft.x - 1f || position.x > topRight.x + 1f
                || position.y < bottomLeft.y - 1f || position.y > topRight.y + 1f)
            {
                Destroy(projectile.gameObject);
                projectiles.RemoveAt(i);
            }
        }
    }

    private void UpdateAsteroids()
    {
        for (int i = asteroids.Count - 1; i >= 0; i--)
        {
            Asteroid asteroid = asteroids[i];
            asteroid.gameObject.transform.position += (Vector3)(asteroid.velocity * Time.deltaTime);

            if (OverlapsAsteroid(asteroid, ship.position, 0.35f))
            {
                if (Time.time >= invulnerableUntil)
                {
                    health--;
                    if (healthSystem != null) healthSystem.ModifyHealth(-1);
                    invulnerableUntil = Time.time + 0.8f;
                    if (health <= 0)
                    {
                        gameOver = true;
                        if (ship != null) ship.gameObject.SetActive(false);
                    }
                }

                Destroy(asteroid.gameObject);
                asteroids.RemoveAt(i);
                continue;
            }

            Vector3 viewportPosition = gameCamera.WorldToViewportPoint(asteroid.gameObject.transform.position);
            if (viewportPosition.x < -0.2f || viewportPosition.x > 1.2f
                || viewportPosition.y < -0.2f || viewportPosition.y > 1.2f)
            {
                Destroy(asteroid.gameObject);
                asteroids.RemoveAt(i);
            }
        }
    }

    private void OnGUI()
    {
        GUIStyle style = new GUIStyle(GUI.skin.label)
        {
            fontSize = 22,
            fontStyle = FontStyle.Bold,
            normal = { textColor = Color.white }
        };
        GUI.Label(new Rect(20f, 16f, 240f, 36f), "HULL: " + Mathf.Max(health, 0) + " / 3", style);

        style.fontSize = 16;
        style.fontStyle = FontStyle.Normal;
        GUI.Label(new Rect(20f, 50f, 500f, 28f), "Move: WASD / Arrows     Fire: Space", style);

        if (gameOver)
        {
            style.fontSize = 48;
            style.alignment = TextAnchor.MiddleCenter;
            GUI.Label(new Rect(0f, 0f, Screen.width, Screen.height), "GAME OVER", style);
        }
    }
}
