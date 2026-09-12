using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace Fort.MG.Gui;

/// <summary>
/// A draggable value control. Dragging the thumb (the router captures the pointer), clicking the
/// track to jump, and the arrow keys / Home / End while focused all change <see cref="Value"/>.
/// </summary>
public class Slider : Widget
{
	private float _minimum;
	private float _maximum = 1f;
	private float _value;
	private float _step;
	private Orientation _orientation = Orientation.Horizontal;
	private float _thumbSize = 12f;
	private float _trackThickness = 4f;
	private bool _dragging;

	public Slider()
	{
		IsFocusable = true;
	}

	public float Minimum
	{
		get => _minimum;
		set
		{
			if (_minimum == value)
				return;

			_minimum = value;
			SetValue(_value, raise: true);
		}
	}

	public float Maximum
	{
		get => _maximum;
		set
		{
			if (_maximum == value)
				return;

			_maximum = value;
			SetValue(_value, raise: true);
		}
	}

	public float Value
	{
		get => _value;
		set => SetValue(value, raise: true);
	}

	/// <summary>Snap increment applied to user input. 0 keeps the slider continuous.</summary>
	public float Step
	{
		get => _step;
		set => _step = MathF.Max(0f, value);
	}

	public Orientation Orientation
	{
		get => _orientation;
		set
		{
			if (_orientation != value)
			{
				_orientation = value;
				InvalidateMeasure();
			}
		}
	}

	public float ThumbSize
	{
		get => _thumbSize;
		set
		{
			if (_thumbSize != value)
			{
				_thumbSize = value;
				InvalidateMeasure();
			}
		}
	}

	public float TrackThickness
	{
		get => _trackThickness;
		set => _trackThickness = value;
	}

	public Color? TrackColor { get; set; }
	public Color? FillColor { get; set; }
	public Color? ThumbColor { get; set; }

	public bool IsDragging => _dragging;

	public event Action<float>? ValueChanged;

	/// <summary>The value across the track in [0, 1], for drawing and label binding.</summary>
	public float NormalizedValue
	{
		get
		{
			float range = _maximum - _minimum;
			return range != 0f ? Math.Clamp((_value - _minimum) / range, 0f, 1f) : 0f;
		}
	}

	protected override Vector2 MeasureOverride(Vector2 available) =>
		_orientation == Orientation.Horizontal
			? new Vector2(120f, _thumbSize)
			: new Vector2(_thumbSize, 120f);

	public override void Draw(GuiRenderer renderer)
	{
		var theme = Theme;
		var trackColor = TrackColor ?? theme?.Background2 ?? new Color(30, 30, 30, 255);
		var fillColor = FillColor ?? theme?.Accent ?? new Color(90, 140, 220, 255);
		var thumbColor = ThumbColor ?? theme?.Foreground1 ?? new Color(210, 210, 210, 255);

		float thumb = EffectiveThumb();
		float thickness = MathF.Max(1f, _trackThickness);
		float norm = NormalizedValue;

		if (_orientation == Orientation.Horizontal)
		{
			float centerY = Bounds.Y + Bounds.Height * 0.5f;
			float start = Bounds.X + thumb * 0.5f;
			float length = MathF.Max(0f, Bounds.Width - thumb);

			renderer.DrawRect(new RectF(Bounds.X, centerY - thickness * 0.5f, Bounds.Width, thickness), trackColor);
			if (norm > 0f)
				renderer.DrawRect(new RectF(start, centerY - thickness * 0.5f, length * norm, thickness), fillColor);

			float thumbX = start + length * norm - thumb * 0.5f;
			renderer.DrawRect(new RectF(thumbX, centerY - thumb * 0.5f, thumb, thumb), thumbColor);
		}
		else
		{
			float centerX = Bounds.X + Bounds.Width * 0.5f;
			float start = Bounds.Y + thumb * 0.5f;
			float length = MathF.Max(0f, Bounds.Height - thumb);

			renderer.DrawRect(new RectF(centerX - thickness * 0.5f, Bounds.Y, thickness, Bounds.Height), trackColor);
			if (norm > 0f)
				renderer.DrawRect(new RectF(centerX - thickness * 0.5f, start, thickness, length * norm), fillColor);

			float thumbY = start + length * norm - thumb * 0.5f;
			renderer.DrawRect(new RectF(centerX - thumb * 0.5f, thumbY, thumb, thumb), thumbColor);
		}
	}

	protected override void OnPointerDown(PointerButton button, Vector2 position)
	{
		if (button != PointerButton.Left)
			return;

		_dragging = true;
		SetValueFromPointer(position);
	}

	protected override void OnPointerDrag(PointerButton button, Vector2 position)
	{
		if (button == PointerButton.Left)
			SetValueFromPointer(position);
	}

	protected override void OnPointerUp(PointerButton button, Vector2 position)
	{
		if (button == PointerButton.Left)
			_dragging = false;
	}

	protected override void OnKeyDown(Keys key, KeyModifiers modifiers)
	{
		switch (key)
		{
			case Keys.Left when _orientation == Orientation.Horizontal:
			case Keys.Down when _orientation == Orientation.Vertical:
				Nudge(-1);
				break;
			case Keys.Right when _orientation == Orientation.Horizontal:
			case Keys.Up when _orientation == Orientation.Vertical:
				Nudge(1);
				break;
			case Keys.Home:
				SetValue(MathF.Min(_minimum, _maximum), raise: true);
				break;
			case Keys.End:
				SetValue(MathF.Max(_minimum, _maximum), raise: true);
				break;
		}
	}

	private void Nudge(int direction)
	{
		float step = _step > 0f ? _step : Range() / 100f;
		SetValue(_value + direction * step, raise: true);
	}

	private void SetValueFromPointer(Vector2 position)
	{
		float thumb = EffectiveThumb();
		float norm;

		if (_orientation == Orientation.Horizontal)
		{
			float start = Bounds.X + thumb * 0.5f;
			float length = Bounds.Width - thumb;
			norm = length > 0f ? (position.X - start) / length : 0f;
		}
		else
		{
			float start = Bounds.Y + thumb * 0.5f;
			float length = Bounds.Height - thumb;
			norm = length > 0f ? (position.Y - start) / length : 0f;
		}

		norm = Math.Clamp(norm, 0f, 1f);
		SetValue(_minimum + norm * Range(), raise: true, snap: true);
	}

	private float EffectiveThumb() =>
		MathF.Max(1f, MathF.Min(_thumbSize, _orientation == Orientation.Horizontal ? Bounds.Height : Bounds.Width));

	private float Range() => _maximum - _minimum;

	private void SetValue(float value, bool raise, bool snap = false)
	{
		float lo = MathF.Min(_minimum, _maximum);
		float hi = MathF.Max(_minimum, _maximum);
		float clamped = Math.Clamp(value, lo, hi);

		if (snap && _step > 0f)
			clamped = Math.Clamp(lo + MathF.Round((clamped - lo) / _step) * _step, lo, hi);

		if (_value == clamped)
			return;

		_value = clamped;
		if (raise)
			ValueChanged?.Invoke(_value);
	}
}
