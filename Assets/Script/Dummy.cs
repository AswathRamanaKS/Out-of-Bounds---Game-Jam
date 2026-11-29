using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class Dummy : MonoBehaviour
{
    [Header("Frames")]
    [SerializeField] GameObject Frame0;
    [SerializeField] Vector3 Frame0pos;
    [SerializeField] GameObject Frame1;
    [SerializeField] Vector3 Frame1pos;
    [SerializeField] GameObject Frame2;
    [SerializeField] Vector3 Frame2pos;
    [SerializeField] GameObject Frame3;
    [SerializeField] Vector3 Frame3pos;
    [SerializeField] GameObject Frame4;
    [SerializeField] Vector3 Frame4pos;
    [SerializeField] GameObject Frame5;
    [SerializeField] Vector3 Frame5pos;
    [SerializeField] GameObject target;
    [SerializeField] GameObject joint1;
    [SerializeField] GameObject joint2;
    [SerializeField] GameObject joint3;
    [SerializeField] GameObject joint4;

    [Header("Actual Angles")]

    [SerializeField] float Angle1;
    [SerializeField] float Angle2;
    [SerializeField] float Angle3;
    [SerializeField] float Angle4;
    [SerializeField] float L = 2.80f;

    [Header("End effector Position")]

    [SerializeField] float posX;
    [SerializeField] float posY;
    [SerializeField] float posZ;

    [SerializeField] Vector3 Endeffpos;
    [SerializeField] Vector3 Igpos;
    [SerializeField] Vector3 globalpos;
    [SerializeField] Vector3 localtarpos;

    [Header("Rotation Matrix")]
    [SerializeField] Vector3 n;
    [SerializeField] Vector3 o;
    [SerializeField] Vector3 a;

    [SerializeField] Vector3 tarn;
    [SerializeField] Vector3 taro;
    [SerializeField] Vector3 tara;

    [SerializeField] GameObject targetpos;

    [Header("Inverse Predicted Angles")]
    [SerializeField] float Theta1;
    [SerializeField] float Theta2P;
    [SerializeField] float Theta2N;
    [SerializeField] float Theta3;
    [SerializeField] float Theta4;

    [Header("dummy Angles")]

    [SerializeField] float phi;
    [SerializeField] float phid;
    [SerializeField] float A;
    [SerializeField] float B;
    [SerializeField] float C;
    [SerializeField] float sa;
    [SerializeField] float sb;
    [SerializeField] float sr;
    [SerializeField] float Lambda;
    [SerializeField] float Delta;
    [SerializeField] float S3;
    [SerializeField] float C3;
    [SerializeField] float cosTheta3;
    [SerializeField] float sinTheta3;
    [SerializeField] float l1;
    [SerializeField] float l2;
    [SerializeField] float l3;
    [SerializeField] float l4;
    [SerializeField] float targetposx;
    [SerializeField] float targetposy;
    [SerializeField] float targetposz;
    private void Start()
    {
        Frame0pos = Frame0.transform.position;
        Frame1pos = Frame1.transform.position;
        Frame2pos = Frame2.transform.position;
        Frame3pos = Frame3.transform.position;
        Frame4pos = Frame4.transform.position;
        Frame5pos = Frame5.transform.position;

        l1 = Vector3.Distance(Frame0.transform.position, Frame1.transform.position);
        l2 = Vector3.Distance(Frame2.transform.position, Frame3.transform.position);
        l3 = Vector3.Distance(Frame3.transform.position, Frame4.transform.position);
        l4 = Vector3.Distance(Frame4.transform.position, Frame5.transform.position);
    }

    void Update()
    {        
        Angle1 = GetSignedAngle(Frame0.transform.right, Frame1.transform.right);
        Angle2 = GetSignedAngle(Frame1.transform.right, Frame2.transform.right);
        Angle3 = GetSignedAngle(Frame2.transform.right, Frame3.transform.right);
        Angle4 = GetSignedAngle(Frame3.transform.right, Frame4.transform.right);
        float AngleInRadians1 = Angle1 * Mathf.Deg2Rad;
        float AngleInRadians2 = Angle2 * Mathf.Deg2Rad;
        float AngleInRadians3 = Angle3 * Mathf.Deg2Rad;
        float AngleInRadians4 = Angle4 * Mathf.Deg2Rad;

        posZ = Mathf.Cos(AngleInRadians1) * L*( Mathf.Cos(AngleInRadians2) + Mathf.Cos(AngleInRadians2 + AngleInRadians3) + Mathf.Cos(AngleInRadians2 + AngleInRadians3 + AngleInRadians4));
        posX = Mathf.Sin(AngleInRadians1) * L*( Mathf.Cos(AngleInRadians2) + Mathf.Cos(AngleInRadians2 + AngleInRadians3) + Mathf.Cos(AngleInRadians2 + AngleInRadians3 + AngleInRadians4));
        posY = L*( Mathf.Sin(AngleInRadians2) + Mathf.Sin(AngleInRadians2 + AngleInRadians3) + Mathf.Sin(AngleInRadians2 + AngleInRadians3 + AngleInRadians4));

        Endeffpos = Frame5.transform.position - Frame2.transform.position;

        Igpos = new Vector3((posX + Frame0.transform.position.x), (posY + Frame0.transform.position.y)*(-1), (posZ + Frame0.transform.position.z));

        globalpos = Frame5.transform.position;

        n = new Vector3(Vector3.Dot(Frame0.transform.right, targetpos.transform.right), Vector3.Dot(Frame0.transform.up, targetpos.transform.right), Vector3.Dot(Frame0.transform.forward, targetpos.transform.right));
        o = new Vector3(Vector3.Dot(Frame0.transform.right, targetpos.transform.forward), Vector3.Dot(Frame0.transform.up, targetpos.transform.forward), Vector3.Dot(Frame0.transform.forward, targetpos.transform.forward));
        a = new Vector3(Vector3.Dot(Frame0.transform.right, targetpos.transform.up), Vector3.Dot(Frame0.transform.up, targetpos.transform.up), Vector3.Dot(Frame0.transform.forward, targetpos.transform.up));

        tarn = new Vector3(Vector3.Dot(Frame0.transform.right, target.transform.right), Vector3.Dot(Frame0.transform.up, target.transform.right), Vector3.Dot(Frame0.transform.forward, target.transform.right));
        taro = new Vector3(Vector3.Dot(Frame0.transform.right, target.transform.forward), Vector3.Dot(Frame0.transform.up, target.transform.forward), Vector3.Dot(Frame0.transform.forward, target.transform.forward));
        tara = new Vector3(Vector3.Dot(Frame0.transform.right, target.transform.up), Vector3.Dot(Frame0.transform.up, target.transform.up), Vector3.Dot(Frame0.transform.forward, target.transform.up));

        targetposx = Frame0.transform.position.x - target.transform.position.x;
        targetposy = Frame0.transform.position.y - target.transform.position.y;
        targetposz = Frame0.transform.position.z - target.transform.position.z;

        localtarpos = new Vector3(targetposx, targetposy, targetposz);
        Theta1 = Mathf.Rad2Deg*Mathf.Atan2(targetposx , targetposz);

        phi = Mathf.Rad2Deg * Mathf.Atan2(tarn[2], tara[2]);
        if (phi < 0)
        {
            phid = (phi + 180);
        }
        else
        {
            phid =  (phi - 180);
        }   
        A = targetposz - (l4 * Mathf.Cos(Mathf.Deg2Rad * Theta1) * Mathf.Cos(Mathf.Deg2Rad * phid));
        B = targetposx - (l4 * Mathf.Sin(Mathf.Deg2Rad * Theta1) * Mathf.Cos(Mathf.Deg2Rad * phid));
        C = targetposy - (l4 * Mathf.Sin(Mathf.Deg2Rad * phid));
        cosTheta3 = (A * A + B * B + C * C -l2*l2 - l3* l3) / (2 *l2*l3);
        sinTheta3 = Mathf.Sqrt(1 - cosTheta3 * cosTheta3);
        Theta3 = Mathf.Atan2(sinTheta3, cosTheta3) * Mathf.Rad2Deg;
        //Theta3 = Mathf.Acos(cosTheta3) * Mathf.Rad2Deg;
        if (float.IsNaN(Theta3))
        {
            Theta3 = 0;
        }
        sa = l3 * Mathf.Sin(Mathf.Deg2Rad * Theta3);
        sb = l2 + l3 * Mathf.Cos(Mathf.Deg2Rad * Theta3);
        sr = Mathf.Sqrt((sa * sa) + (sb * sb));  

        Theta2P = Mathf.Rad2Deg*(Mathf.Atan(C + Mathf.Sqrt((sr * sr) - (C * C))) - Mathf.Atan2(sa,sb));
        Theta2N = Mathf.Rad2Deg*(Mathf.Atan(C - Mathf.Pow(((sr * sr) - (C * C)), 0.5f)) - Mathf.Atan2(sa,sb));

        Theta4 = phid - Theta2P - Theta3;

        joint1.transform.eulerAngles = new Vector3(0, -90+ Theta1, -90);
        joint2.transform.eulerAngles = new Vector3(0, 90, 90+Theta2P);
        joint3.transform.eulerAngles = new Vector3(0, 90, 90+Theta3);
        joint4.transform.eulerAngles = new Vector3(0, 90, 90+Theta4);
    }
    float GetSignedAngle(Vector3 from, Vector3 to)
    {
        float angle = Vector3.Angle(from, to);
        Vector3 cross = Vector3.Cross(from, to);
        if (cross.x < 0)
        {
            return -angle;
        }
        else
        {
            return angle;
        }
    }   
}