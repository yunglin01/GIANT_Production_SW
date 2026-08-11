#define GIANT_type

#if Classified_type
#undef Bosch_type
#undef DJI_type
#undef GIANT_type
#elif Bosch_type
#undef Classified_type
#undef DJI_type
#undef GIANT_type
#elif DJI_type
#undef Classified_type
#undef Bosch_type
#undef GIANT_type
#elif GIANT_type
#undef Bosch_type
#undef DJI_type
#undef Classified_type
#endif

using System;

public enum ComponentsENUM
{
	M = 11,
	P,
	G,
	H
}

public enum ProductENUM
{
	reserve,
	C = 11,
	B,
	F,
	R,
	S,
	Z
}

public enum TypeENUM
{
	reserve,
	CC = 111,
	BH,
}

public struct BarcodeModel
{
	public string barcode;
	public string components;
	public string product;
	public string type;
	public string version;
	public string manufacturer;
	public string SerialNumberber;
}

class Barcode_Decode
{
#if Classified_type
	private const string motor_product = "0";
	private const string motor_type = "00";

	private const string pcb_product = "R";
	private const string pcb_type = "00";

	private const string gb_product = "R";
	private const string gb_type = "CC";
	private const string gb_version_H = "0";
#elif Bosch_type
	private const string motor_product = "0";
	private const string motor_type = "01";

	private const string pcb_product = "R";
	private const string pcb_type = "01";

	private const string sh_pcb_product = "S";
	private const string sh_pcb_type = "00";

	private const string gb_product = "R";
	private const string gb_type = "BH";
	private const string gb_version_H = "0";

	private const string housing_product = "S";
	private const string housing_type = "BH";
	private const string housing__version_H = "0";
#elif DJI_type
	private const string motor_product = "0";
	private const string motor_type = "03";

	private const string pcb_product = "R";
	private const string pcb_type = "03";

	private const string gb_product = "R";
	private const string gb_type = "DJ";
	private const string gb_version_H = "0";
#elif GIANT_type
    private const string motor_product = "0";
    private const string motor_type = "03";

    private const string pcb_product = "R";
    private const string pcb_type = "04";

    private const string gb_product = "R";
    private const string gb_type = "GT";
    private const string gb_version_H = "0";
#endif

    public bool qrcode_check_legal(string barcode_string)
	{
		if (barcode_string.Length != 14) return false;
		BarcodeModel temp = new BarcodeModel();
		temp.barcode = barcode_string;
		temp.components = barcode_string.Substring(0, 1);
		temp.product = barcode_string.Substring(1, 1);
		temp.type = barcode_string.Substring(2, 2);
		temp.version = barcode_string.Substring(4, 2);
		temp.manufacturer = barcode_string.Substring(6, 2);
		temp.SerialNumberber = barcode_string.Substring(8, 6);


		if (Enum.TryParse(temp.components, out ComponentsENUM components) && Enum.IsDefined(typeof(ComponentsENUM), components))
		{
			bool b1 = true;
			switch (components)
			{
				case ComponentsENUM.M:
					{
						b1 = temp.product.Equals(motor_product) && b1;
						b1 = temp.type.Equals(motor_type) && b1;
						return b1;
					}
				case ComponentsENUM.P:
					{
#if Classified_type
						b1 = temp.product.Equals(pcb_product) && b1;
						b1 = temp.type.Equals(pcb_type) && b1;
#elif Bosch_type
						if (temp.product.Equals(pcb_product))
						{
							b1 = temp.type.Equals(pcb_type) && b1;
						}
						else if (temp.product.Equals(sh_pcb_product))
						{
							b1 = temp.type.Equals(sh_pcb_type) && b1;
						}
						else
						{
							return false;
						}
#elif DJI_type||GIANT_type
						if (temp.product.Equals(pcb_product))
						{
							b1 = temp.type.Equals(pcb_type) && b1;
						}
						else
						{
							return false;
						}
#endif
						return b1;
					}
				case ComponentsENUM.G:
					{
						b1 = temp.product.Equals(gb_product) && b1;
						b1 = temp.type.Equals(gb_type) && b1;
						b1 = temp.version[0].ToString().Equals(gb_version_H) && b1;
						return b1;
					}
#if Bosch_type
				case ComponentsENUM.H:
					{
						b1 = temp.product.Equals(housing_product) && b1;
						b1 = temp.type.Equals(housing_type) && b1;
						b1 = temp.version[0].ToString().Equals(housing__version_H) && b1;
						return b1;
					}
#endif
				default:
					{
						break;
					}
			}
		}
		return false;
	}
}
